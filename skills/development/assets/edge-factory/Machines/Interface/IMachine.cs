namespace Edge.Machines.Interface;

/// <summary>提供离线装配结果的只读描述。</summary>
public interface IMachine
{
    /// <summary>返回设备编号、机型名称和协议，供核对装配结果。</summary>
    /// <returns>包含设备编号、机型和协议的描述文本。</returns>
    string Describe();
}
