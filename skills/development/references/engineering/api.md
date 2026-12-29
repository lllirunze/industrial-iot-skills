# REST contracts for new Backend endpoints

Use `/api/v1/{feature}/{operation}` with a singular feature and a camelCase action. Preserve deployed contracts, including old pagination or DELETE bindings. Introduce a new route version for incompatible changes (removal, rename, type, unit or meaning changes); prove compatibility with old clients before treating an optional addition as compatible. Keep command submission and other business operations in REST, not the SignalR Hub.

## Bind one typed request per operation

Under `/api/v1/device`, use camelCase query keys and [JSON fields](../languages/csharp/conventions.md#json-contracts). Bind business inputs directly, without a response envelope.

| Method and action | Input | Successful `data` by default |
|---|---|---|
| `GET /detail?deviceId=D03` | Query | `DeviceResponse` |
| `GET /list` | Query filters for a bounded set, no pagination | Array (`Result<List<T>>`), even if empty |
| `POST /page` | JSON `PagedRequest<TFilter>` | `PagedResult<T>` |
| `POST /create` | JSON `CreateDeviceRequest` | Created identifier, e.g. `{"deviceId":"D03"}` |
| `PUT /update` | JSON `UpdateDeviceRequest`, ID and all writable fields | `null` |
| `DELETE /delete` | `[FromBody] DeleteDeviceRequest request` with `{"deviceId":"D03"}` | `null` |
| `POST /batchCreate`, `PUT /batchUpdate` | JSON object with `devices` array | Agreed batch summary or `null` |
| `POST /batchDelete` | JSON `{"deviceIds":["D03","D04"]}` | Agreed batch summary or `null` |
| `POST /submitCommand` (only if authorized control is in scope) | JSON target, action and correlation details | HTTP 202 after committed acceptance: command ID and **current** stage, not proof of PLC acceptance or motion |

- Single DELETE uses JSON, not path or query IDs. DELETE bodies are a team convention, not universally supported. Verify client, generated OpenAPI operation, gateway and server preserve the body. Reject a stripped or missing ID without side effects; never silently change binding. Repeating PUT must not append records or trigger actions.
- Name batch collections by purpose (`userIds`, `roleIds`, or `items`/`ids` for generic lists). Define atomicity per operation, not by caller flag: roll back transactional changes together or report independent outcomes in a successful batch summary. Record each machine's actual evidence independently; a database rollback cannot undo motion. Return task IDs for asynchronous jobs and document any operation-specific output.

## Separate ordinary lists from pages

`POST /api/v1/device/page` is read-only. Example body: `{"filter":{"deviceType":"ShipLoader"},"pageIndex":1,"pageSize":20,"sortBy":"deviceId","sortOrder":"asc"}`. Keep conditions inside `filter` and other keys flat. Allowlist sortable keys and `asc`/`desc`; map keys to typed expressions, never interpolate SQL. Use a stable unique tie-breaker.

Bind `Pagination` settings at startup, e.g. `{"DefaultPageIndex":1,"DefaultPageSize":20,"MaxPageSize":100}`. Validate positive defaults and limits. Apply defaults only for omitted fields; reject invalid index (< 1), size (outside 1 through the configured maximum) or invalid sort with HTTP 400 before querying. Guard offset arithmetic against overflow. Count `total` after authorization and filtering, before slicing; `totalPages` rounds up, including zero for no matches.

## Return exactly one Result<T> per JSON response

Return the actual HTTP status; `code` is that number, not a business code. `success` matches 2xx. Generate `traceId` from the current W3C `Activity.TraceId` (`Activity.Current.TraceId.ToHexString()` with an active request activity); ensure an activity exists even for errors. `timestamp` is the UTC response time with three fractional digits. Negotiate `message` from `Accept-Language` against configured `Localization.SupportedLanguages`, falling back to `Localization.DefaultLanguage` for missing or unsupported languages (example: `zh-CN`, supported `zh-CN` and `en-US`). Localize text, not identifiers or enum names.

HTTP 200, `Result<PagedResult<T>>`, no matches:

```json
{
  "success": true,
  "code": 200,
  "message": "Success",
  "data": {"items": [], "total": 0, "pageIndex": 1, "pageSize": 20, "totalPages": 0},
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "timestamp": "2026-12-29T12:00:00.123Z"
}
```

HTTP 200, `GET /api/v1/device/getState?deviceId=D03` after accepting the [ship loader observation](../messaging/receipts.md). This REST response and the [push event](../messaging/signalr.md) use independent types. Position is in meters; unavailable current position is `null`. The query has its own trace and response time.

```json
{
  "success": true,
  "code": 200,
  "message": "Success",
  "data": {"deviceId":"D03","deviceType":"ShipLoader","position":12.3},
  "traceId": "a3ce929d0e0e47364bf92f3577b34da6",
  "timestamp": "2026-12-29T12:00:01.000Z"
}
```

HTTP 400, invalid request:

```json
{
  "success": false,
  "code": 400,
  "message": "Invalid request parameters",
  "data": null,
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "timestamp": "2026-12-29T12:00:00.123Z"
}
```

Keep `data: null` on failures or JSON results with no value (use a nullable payload, not `default(int)`). No JSON for 204 or binary downloads. Map outcomes once at the HTTP boundary, not `Result<Result<T>>`. Preserve 401, 403, 404, 409 and 500 for authentication, authorization, missing resources, conflicts and unexpected failures. Include automatic ASP.NET Core binding failures (`InvalidModelStateResponseFactory`), authorization errors and exception handling in response tests. Log sanitized field names and reasons with the trace ID, not sensitive input, stack traces in responses or a public `errors` array.

## Document and verify

For new .NET 9+ projects, use `Microsoft.AspNetCore.OpenApi` (`builder.Services.AddOpenApi()`) and `Scalar.AspNetCore`. Map `app.MapOpenApi()` and `app.MapScalarApiReference()` only inside `app.Environment.IsDevelopment()` by default. Keep compatible tooling on older targets. Enable XML documentation output, document Controller methods and every contract type and field, and verify descriptions and status-specific schemas in the generated document; use the target's supported metadata integration where XML is not imported automatically. Do not expose interactive control to bypass authorization.

Offline, exercise a test host with fakes: 21 authorized matches yield 21 list entries, then pages of 20 and 1 with `totalPages: 2`. Check the two samples above, language fallback, no writes on malformed DELETE and no command publication from queries. A missing command target must never reach the publisher. A network intermediary not tested remains unverified.
