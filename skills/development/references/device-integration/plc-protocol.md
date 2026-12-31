# PLC point tables and business payloads

## Map the body, not the connection

For new fixed bodies use separate `ReceivePacket` and `SendPacket` structs under the machine's `Protocol/`, with `LayoutKind.Explicit`, `Size` and `FieldOffset`. Each direction has its own size in bytes; do not duplicate it in JSON. Prefer fixed bodies with reserved space for new custom protocols. Use explicit parsing for variable layouts. Keep existing working decoders. The [TCP module](tcp.md) owns the outer envelope; never include its header in a body offset.

For example, use `"ByteOrder": "BigEndian"` in `Config/ScraperConfig.json` for a new custom point table, or `LittleEndian` as specified. Reject unknown settings. Confirm 32-bit word order separately; byte swapping alone does not imply swapping words. Do not guess an existing site's layout. Prefer `BinaryPrimitives` in `Communication/Tcp/Utils/ByteConverter.cs`, and use `BitHelper.cs` there for bit operations. Keep `[Flags]` meanings in the machine protocol. Neither helper owns units or business decisions.

| Body offset | Fictional scraper input | Meaning |
|---|---|---|
| 0–1 | Unsigned 16-bit count | Chain speed, 0.01 m/s per count; `FFFF` unavailable |
| 2 | Status byte | Bit 0 running, bit 1 fault, remaining bits reserved |
| 3 | `Reserve3` | One reserved byte |

Declare **each** reserved byte as `public byte ReserveX;` with X equal to its zero-based offset, even in a long run. Keep offsets stable when a reserve is assigned. Document byte range, meaning, units, multiplier and special values where applicable using [project conventions](../languages/csharp/conventions.md#xml-documentation-and-inline-comments). Do not split a layout just to shorten the file. Only consider nested structs for regions already defined by the point table.

### Convert once

1. Validate the session binding, direction, version and any wire identity **before** updating state. Reject a wrong source; it is not a missing measurement. The offline example assumes an already bound stream.
2. For a complete, integrity-checked body with the agreed fixed-layout compatibility policy, copy the prefix up to `Size` into a zeroed buffer. Ignore extra body bytes, never the following frame. Keep the actual byte count. A field touching padding has no observed value: do not infer zero, a cleared alarm, an edge, an echo or permission to start. Do not apply this policy to incomplete streams, corrupt frames or protocols requiring exact size.
3. `ReceiveParser` maps bytes to a typed observation. Handle byte order, scaling, sentinels and bit extraction here, not business thresholds. A true zero stays zero. Preserve independent valid fields when one measurement is unavailable. A measurement outside a business limit may be real: let the machine evaluate it. Default to plain `class` with `get; set;` for data; use immutable `record class` and immutable members when retaining frames. Only `Machine.Observe` updates state.
4. `SendBuilder` takes a snapshot and encodes the other direction. Apply the inverse conversion once, check representability, preserve unrelated bits and follow the agreed reserve values. Do not silently clamp. Never add a write path to a read-only site.

### Offline replay

Use the [collection test instructions](drivers.md#running-the-scraper-collection-flow-tests) in a temporary copy. The [framed tests](../../assets/scraper-collection/tests/Edge.Tests/Machines/Scraper/ScraperFrameTests.cs) use a fictional one-byte body count (maximum 16), the body and a one-byte XOR of count and body. `03 00 50 01 52` means 0.8 m/s, running, no transmitted reserve. Neither the length convention nor XOR is a site default. Compare split reads, adjacent frames, bad checks, partial EOF and missing fields. The older two-byte replay is a separate layout, not this wire format.

## Each machine type maintains its own PLC protocol

For example, the configuration key `ScraperV1` maps to `Edge/Machines/Scraper/Protocol/ScraperProtocolV1.cs`. When adding an incompatible point-table version for the same machine type, add `ScraperProtocolV2.cs` to that directory and update the startup mapping accordingly. Preserve the existing configuration key and do not let other machine types reference the scraper's point table directly.

TCP drivers handle connections and byte-level sending and receiving. Protocol implementations convert raw fields into observations with units, and business objects receive only observations. Offline, represent the same position with samples from two versions that use different byte orders and verify that both decode to the same result; the TCP driver and business logic do not need an additional version branch.

## Define a field before implementing conversion

Verify model, version, direction, offset, bit order, width, signedness, endianness, unit, scaling factor, rounding, range, invalid code, source, freshness, and confirmation conditions. For control bits, also verify level or pulse, who resets them, and the semantics of repetition.

Fictional sample: The upstream position field is a two-byte big-endian unsigned integer with 0.1 m per count; `FFFF` is invalid. First validate the complete frame, then pass this field to the decoder; callers must still validate the site range and quality.

```csharp
public static class PositionCodec
{
    public static decimal? DecodeMeasuredPositionM(System.ReadOnlySpan<byte> field)
    {
        if (field.Length != 2)
        {
            return null;
        }

        ushort raw = System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(field);
        // Zero meters is a valid position; only the protocol's reserved code means this field is unavailable.
        return raw == ushort.MaxValue ? null : raw / 10m;
    }
}
```

Check against independent byte samples: `00 7B` → 12.3 m, `00 00` → 0 m, and `FF FF` or a one-byte-short field → missing measurement, with the calling code recording the reason in each case. Round-trip tests alone may let both ends share the same mistake. For downstream data, scale only once in the corresponding machine type's protocol implementation. When no rounding is specified for 12.34 m, reject it; do not truncate or clamp the value.
