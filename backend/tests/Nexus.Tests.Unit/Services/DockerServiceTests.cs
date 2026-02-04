// Nexus.Tests.Unit/Services/DockerServiceTests.cs
// Docker 服务单元测试

using Nexus.Core.DTOs;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// Docker 服务 DTO 单元测试
/// 验证 Docker 相关 DTO 的正确性
/// </summary>
public class DockerServiceTests
{
    #region ContainerDetailDto 测试

    /// <summary>
    /// 测试：ContainerDetailDto 应正确创建并包含所有属性
    /// Validates: Requirements 3.2
    /// </summary>
    [Fact]
    public void ContainerDetailDto_ShouldCreateWithAllProperties()
    {
        // Arrange
        var config = new ContainerConfigDto(
            Hostname: "test-host",
            User: "root",
            WorkingDir: "/app",
            Entrypoint: new List<string> { "/bin/sh" }.AsReadOnly(),
            Cmd: new List<string> { "-c", "echo hello" }.AsReadOnly(),
            Env: new List<string> { "PATH=/usr/bin", "HOME=/root" }.AsReadOnly()
        );

        var networkInfo = new NetworkInfoDto(
            NetworkId: "network-123",
            EndpointId: "endpoint-456",
            Gateway: "172.17.0.1",
            IpAddress: "172.17.0.2",
            IpPrefixLen: 16,
            MacAddress: "02:42:ac:11:00:02"
        );

        var networks = new Dictionary<string, NetworkInfoDto>
        {
            ["bridge"] = networkInfo
        };

        var portBindings = new Dictionary<string, IReadOnlyList<PortBindingDto>>
        {
            ["80/tcp"] = new List<PortBindingDto>
            {
                new PortBindingDto("0.0.0.0", "8080")
            }.AsReadOnly()
        };

        var networkSettings = new NetworkSettingsDto(
            Networks: networks,
            Ports: portBindings
        );

        var mounts = new List<MountDto>
        {
            new MountDto(
                Type: "bind",
                Source: "/host/data",
                Destination: "/container/data",
                Mode: "rw",
                RW: true
            )
        }.AsReadOnly();

        var restartPolicy = new RestartPolicyDto(
            Name: "always",
            MaximumRetryCount: 0
        );

        var hostConfig = new HostConfigDto(
            Memory: 536870912, // 512MB
            MemorySwap: 1073741824, // 1GB
            CpuShares: 1024,
            NanoCpus: 1000000000, // 1 CPU
            RestartPolicy: restartPolicy,
            Binds: new List<string> { "/host/data:/container/data" }.AsReadOnly(),
            NetworkMode: "bridge"
        );

        // Act
        var detail = new ContainerDetailDto(
            Id: "abc123def456",
            Name: "test-container",
            Image: "nginx:latest",
            ImageId: "sha256:abc123",
            State: "running",
            Status: "Up 2 hours",
            Created: DateTime.UtcNow,
            Config: config,
            NetworkSettings: networkSettings,
            Mounts: mounts,
            HostConfig: hostConfig
        );

        // Assert
        detail.Id.Should().Be("abc123def456");
        detail.Name.Should().Be("test-container");
        detail.Image.Should().Be("nginx:latest");
        detail.State.Should().Be("running");
        detail.Config.Should().NotBeNull();
        detail.Config.Hostname.Should().Be("test-host");
        detail.Config.Env.Should().HaveCount(2);
        detail.NetworkSettings.Should().NotBeNull();
        detail.NetworkSettings.Networks.Should().ContainKey("bridge");
        detail.NetworkSettings.Ports.Should().ContainKey("80/tcp");
        detail.Mounts.Should().HaveCount(1);
        detail.HostConfig.Should().NotBeNull();
        detail.HostConfig.Memory.Should().Be(536870912);
        detail.HostConfig.RestartPolicy.Name.Should().Be("always");
    }

    /// <summary>
    /// 测试：ContainerConfigDto 应正确处理空列表
    /// Validates: Requirements 3.2
    /// </summary>
    [Fact]
    public void ContainerConfigDto_ShouldHandleEmptyLists()
    {
        // Arrange & Act
        var config = new ContainerConfigDto(
            Hostname: "",
            User: "",
            WorkingDir: "",
            Entrypoint: Array.Empty<string>(),
            Cmd: Array.Empty<string>(),
            Env: Array.Empty<string>()
        );

        // Assert
        config.Hostname.Should().BeEmpty();
        config.Entrypoint.Should().BeEmpty();
        config.Cmd.Should().BeEmpty();
        config.Env.Should().BeEmpty();
    }

    /// <summary>
    /// 测试：NetworkSettingsDto 应正确处理多个网络
    /// Validates: Requirements 3.6
    /// </summary>
    [Fact]
    public void NetworkSettingsDto_ShouldHandleMultipleNetworks()
    {
        // Arrange
        var networks = new Dictionary<string, NetworkInfoDto>
        {
            ["bridge"] = new NetworkInfoDto(
                NetworkId: "net1",
                EndpointId: "ep1",
                Gateway: "172.17.0.1",
                IpAddress: "172.17.0.2",
                IpPrefixLen: 16,
                MacAddress: "02:42:ac:11:00:02"
            ),
            ["custom-network"] = new NetworkInfoDto(
                NetworkId: "net2",
                EndpointId: "ep2",
                Gateway: "192.168.1.1",
                IpAddress: "192.168.1.100",
                IpPrefixLen: 24,
                MacAddress: "02:42:c0:a8:01:64"
            )
        };

        var ports = new Dictionary<string, IReadOnlyList<PortBindingDto>>();

        // Act
        var networkSettings = new NetworkSettingsDto(
            Networks: networks,
            Ports: ports
        );

        // Assert
        networkSettings.Networks.Should().HaveCount(2);
        networkSettings.Networks.Should().ContainKey("bridge");
        networkSettings.Networks.Should().ContainKey("custom-network");
        networkSettings.Networks["bridge"].IpAddress.Should().Be("172.17.0.2");
        networkSettings.Networks["custom-network"].IpAddress.Should().Be("192.168.1.100");
    }

    /// <summary>
    /// 测试：MountDto 应正确表示只读挂载
    /// Validates: Requirements 3.5
    /// </summary>
    [Fact]
    public void MountDto_ShouldRepresentReadOnlyMount()
    {
        // Arrange & Act
        var mount = new MountDto(
            Type: "bind",
            Source: "/host/config",
            Destination: "/container/config",
            Mode: "ro",
            RW: false
        );

        // Assert
        mount.Type.Should().Be("bind");
        mount.Source.Should().Be("/host/config");
        mount.Destination.Should().Be("/container/config");
        mount.Mode.Should().Be("ro");
        mount.RW.Should().BeFalse();
    }

    /// <summary>
    /// 测试：HostConfigDto 应正确表示资源限制
    /// Validates: Requirements 3.7
    /// </summary>
    [Fact]
    public void HostConfigDto_ShouldRepresentResourceLimits()
    {
        // Arrange
        var restartPolicy = new RestartPolicyDto("on-failure", 3);

        // Act
        var hostConfig = new HostConfigDto(
            Memory: 1073741824, // 1GB
            MemorySwap: 2147483648, // 2GB
            CpuShares: 512,
            NanoCpus: 500000000, // 0.5 CPU
            RestartPolicy: restartPolicy,
            Binds: Array.Empty<string>(),
            NetworkMode: "host"
        );

        // Assert
        hostConfig.Memory.Should().Be(1073741824);
        hostConfig.MemorySwap.Should().Be(2147483648);
        hostConfig.CpuShares.Should().Be(512);
        hostConfig.NanoCpus.Should().Be(500000000);
        hostConfig.RestartPolicy.Name.Should().Be("on-failure");
        hostConfig.RestartPolicy.MaximumRetryCount.Should().Be(3);
        hostConfig.NetworkMode.Should().Be("host");
    }

    /// <summary>
    /// 测试：PortBindingDto 应正确表示端口映射
    /// Validates: Requirements 3.3
    /// </summary>
    [Fact]
    public void PortBindingDto_ShouldRepresentPortMapping()
    {
        // Arrange & Act
        var portBinding = new PortBindingDto(
            HostIp: "127.0.0.1",
            HostPort: "8080"
        );

        // Assert
        portBinding.HostIp.Should().Be("127.0.0.1");
        portBinding.HostPort.Should().Be("8080");
    }

    /// <summary>
    /// 测试：多端口绑定应正确处理
    /// Validates: Requirements 3.3
    /// </summary>
    [Fact]
    public void NetworkSettingsDto_ShouldHandleMultiplePortBindings()
    {
        // Arrange
        var ports = new Dictionary<string, IReadOnlyList<PortBindingDto>>
        {
            ["80/tcp"] = new List<PortBindingDto>
            {
                new PortBindingDto("0.0.0.0", "8080"),
                new PortBindingDto("0.0.0.0", "8081")
            }.AsReadOnly(),
            ["443/tcp"] = new List<PortBindingDto>
            {
                new PortBindingDto("0.0.0.0", "8443")
            }.AsReadOnly()
        };

        // Act
        var networkSettings = new NetworkSettingsDto(
            Networks: new Dictionary<string, NetworkInfoDto>(),
            Ports: ports
        );

        // Assert
        networkSettings.Ports.Should().HaveCount(2);
        networkSettings.Ports["80/tcp"].Should().HaveCount(2);
        networkSettings.Ports["443/tcp"].Should().HaveCount(1);
    }

    #endregion

    #region 环境变量测试

    /// <summary>
    /// 测试：环境变量应正确解析
    /// Validates: Requirements 3.4
    /// </summary>
    [Fact]
    public void ContainerConfigDto_ShouldContainEnvironmentVariables()
    {
        // Arrange
        var envVars = new List<string>
        {
            "DATABASE_URL=postgres://localhost:5432/db",
            "API_KEY=secret123",
            "DEBUG=true",
            "EMPTY_VAR="
        }.AsReadOnly();

        // Act
        var config = new ContainerConfigDto(
            Hostname: "test",
            User: "",
            WorkingDir: "/app",
            Entrypoint: Array.Empty<string>(),
            Cmd: Array.Empty<string>(),
            Env: envVars
        );

        // Assert
        config.Env.Should().HaveCount(4);
        config.Env.Should().Contain("DATABASE_URL=postgres://localhost:5432/db");
        config.Env.Should().Contain("API_KEY=secret123");
        config.Env.Should().Contain("DEBUG=true");
        config.Env.Should().Contain("EMPTY_VAR=");
    }

    #endregion

    #region 网络管理 DTO 测试

    /// <summary>
    /// 测试：NetworkDto 应正确创建并包含所有属性
    /// Validates: Requirements 6.1, 6.2
    /// </summary>
    [Fact]
    public void NetworkDto_ShouldCreateWithAllProperties()
    {
        // Arrange & Act
        var network = new NetworkDto(
            Id: "abc123def456",
            Name: "my-network",
            Driver: "bridge",
            Scope: "local",
            ContainerCount: 3,
            Created: DateTime.UtcNow
        );

        // Assert
        network.Id.Should().Be("abc123def456");
        network.Name.Should().Be("my-network");
        network.Driver.Should().Be("bridge");
        network.Scope.Should().Be("local");
        network.ContainerCount.Should().Be(3);
        network.Created.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    /// <summary>
    /// 测试：NetworkDetailDto 应正确创建并包含完整配置
    /// Validates: Requirements 6.5
    /// </summary>
    [Fact]
    public void NetworkDetailDto_ShouldCreateWithFullConfiguration()
    {
        // Arrange
        var ipamConfig = new IpamConfigDto(
            Driver: "default",
            Config: new List<IpamPoolConfigDto>
            {
                new IpamPoolConfigDto(
                    Subnet: "172.18.0.0/16",
                    Gateway: "172.18.0.1",
                    IpRange: null
                )
            }.AsReadOnly()
        );

        var containers = new Dictionary<string, ContainerEndpointDto>
        {
            ["container1"] = new ContainerEndpointDto(
                Name: "web-server",
                EndpointId: "ep-123",
                MacAddress: "02:42:ac:12:00:02",
                IPv4Address: "172.18.0.2/16",
                IPv6Address: ""
            ),
            ["container2"] = new ContainerEndpointDto(
                Name: "database",
                EndpointId: "ep-456",
                MacAddress: "02:42:ac:12:00:03",
                IPv4Address: "172.18.0.3/16",
                IPv6Address: ""
            )
        };

        var labels = new Dictionary<string, string>
        {
            ["com.example.project"] = "nexus",
            ["com.example.environment"] = "development"
        };

        // Act
        var networkDetail = new NetworkDetailDto(
            Id: "network-full-id-123456",
            Name: "custom-network",
            Driver: "bridge",
            Scope: "local",
            Ipam: ipamConfig,
            Containers: containers,
            Created: DateTime.UtcNow,
            Internal: false,
            Attachable: true,
            Ingress: false,
            Labels: labels
        );

        // Assert
        networkDetail.Id.Should().Be("network-full-id-123456");
        networkDetail.Name.Should().Be("custom-network");
        networkDetail.Driver.Should().Be("bridge");
        networkDetail.Scope.Should().Be("local");
        networkDetail.Internal.Should().BeFalse();
        networkDetail.Attachable.Should().BeTrue();
        networkDetail.Ingress.Should().BeFalse();
        
        // 验证 IPAM 配置
        networkDetail.Ipam.Should().NotBeNull();
        networkDetail.Ipam.Driver.Should().Be("default");
        networkDetail.Ipam.Config.Should().HaveCount(1);
        networkDetail.Ipam.Config[0].Subnet.Should().Be("172.18.0.0/16");
        networkDetail.Ipam.Config[0].Gateway.Should().Be("172.18.0.1");
        
        // 验证容器端点
        networkDetail.Containers.Should().HaveCount(2);
        networkDetail.Containers.Should().ContainKey("container1");
        networkDetail.Containers.Should().ContainKey("container2");
        networkDetail.Containers["container1"].Name.Should().Be("web-server");
        networkDetail.Containers["container1"].IPv4Address.Should().Be("172.18.0.2/16");
        
        // 验证标签
        networkDetail.Labels.Should().HaveCount(2);
        networkDetail.Labels.Should().ContainKey("com.example.project");
        networkDetail.Labels["com.example.project"].Should().Be("nexus");
    }

    /// <summary>
    /// 测试：IpamConfigDto 应正确处理多个子网配置
    /// Validates: Requirements 6.3
    /// </summary>
    [Fact]
    public void IpamConfigDto_ShouldHandleMultipleSubnets()
    {
        // Arrange & Act
        var ipamConfig = new IpamConfigDto(
            Driver: "default",
            Config: new List<IpamPoolConfigDto>
            {
                new IpamPoolConfigDto(
                    Subnet: "10.0.0.0/24",
                    Gateway: "10.0.0.1",
                    IpRange: "10.0.0.128/25"
                ),
                new IpamPoolConfigDto(
                    Subnet: "10.0.1.0/24",
                    Gateway: "10.0.1.1",
                    IpRange: null
                )
            }.AsReadOnly()
        );

        // Assert
        ipamConfig.Driver.Should().Be("default");
        ipamConfig.Config.Should().HaveCount(2);
        ipamConfig.Config[0].Subnet.Should().Be("10.0.0.0/24");
        ipamConfig.Config[0].IpRange.Should().Be("10.0.0.128/25");
        ipamConfig.Config[1].Subnet.Should().Be("10.0.1.0/24");
        ipamConfig.Config[1].IpRange.Should().BeNull();
    }

    /// <summary>
    /// 测试：ContainerEndpointDto 应正确表示容器网络端点
    /// Validates: Requirements 6.5
    /// </summary>
    [Fact]
    public void ContainerEndpointDto_ShouldRepresentContainerEndpoint()
    {
        // Arrange & Act
        var endpoint = new ContainerEndpointDto(
            Name: "nginx-container",
            EndpointId: "endpoint-abc123",
            MacAddress: "02:42:ac:11:00:02",
            IPv4Address: "172.17.0.2/16",
            IPv6Address: "fd00::2/64"
        );

        // Assert
        endpoint.Name.Should().Be("nginx-container");
        endpoint.EndpointId.Should().Be("endpoint-abc123");
        endpoint.MacAddress.Should().Be("02:42:ac:11:00:02");
        endpoint.IPv4Address.Should().Be("172.17.0.2/16");
        endpoint.IPv6Address.Should().Be("fd00::2/64");
    }

    /// <summary>
    /// 测试：CreateNetworkRequest 应正确创建带默认值
    /// Validates: Requirements 6.3
    /// </summary>
    [Fact]
    public void CreateNetworkRequest_ShouldCreateWithDefaults()
    {
        // Arrange & Act
        var request = new CreateNetworkRequest(Name: "test-network");

        // Assert
        request.Name.Should().Be("test-network");
        request.Driver.Should().Be("bridge"); // 默认值
        request.Subnet.Should().BeNull();
        request.Gateway.Should().BeNull();
        request.Internal.Should().BeFalse(); // 默认值
        request.Attachable.Should().BeFalse(); // 默认值
        request.Labels.Should().BeNull();
    }

    /// <summary>
    /// 测试：CreateNetworkRequest 应正确创建带完整配置
    /// Validates: Requirements 6.3
    /// </summary>
    [Fact]
    public void CreateNetworkRequest_ShouldCreateWithFullConfiguration()
    {
        // Arrange
        var labels = new Dictionary<string, string>
        {
            ["app"] = "nexus",
            ["tier"] = "backend"
        };

        // Act
        var request = new CreateNetworkRequest(
            Name: "custom-network",
            Driver: "overlay",
            Subnet: "192.168.100.0/24",
            Gateway: "192.168.100.1",
            Internal: true,
            Attachable: true,
            Labels: labels
        );

        // Assert
        request.Name.Should().Be("custom-network");
        request.Driver.Should().Be("overlay");
        request.Subnet.Should().Be("192.168.100.0/24");
        request.Gateway.Should().Be("192.168.100.1");
        request.Internal.Should().BeTrue();
        request.Attachable.Should().BeTrue();
        request.Labels.Should().NotBeNull();
        request.Labels.Should().HaveCount(2);
        request.Labels!["app"].Should().Be("nexus");
    }

    /// <summary>
    /// 测试：CreateNetworkResult 应正确表示成功结果
    /// Validates: Requirements 6.3
    /// </summary>
    [Fact]
    public void CreateNetworkResult_ShouldRepresentSuccessResult()
    {
        // Arrange & Act
        var result = new CreateNetworkResult(
            Success: true,
            NetworkId: "net-abc123",
            Message: "网络创建成功"
        );

        // Assert
        result.Success.Should().BeTrue();
        result.NetworkId.Should().Be("net-abc123");
        result.Message.Should().Be("网络创建成功");
    }

    /// <summary>
    /// 测试：CreateNetworkResult 应正确表示失败结果
    /// Validates: Requirements 6.3
    /// </summary>
    [Fact]
    public void CreateNetworkResult_ShouldRepresentFailureResult()
    {
        // Arrange & Act
        var result = new CreateNetworkResult(
            Success: false,
            NetworkId: null,
            Message: "网络名称已存在"
        );

        // Assert
        result.Success.Should().BeFalse();
        result.NetworkId.Should().BeNull();
        result.Message.Should().Be("网络名称已存在");
    }

    /// <summary>
    /// 测试：NetworkDetailDto 应正确处理空容器列表
    /// Validates: Requirements 6.5
    /// </summary>
    [Fact]
    public void NetworkDetailDto_ShouldHandleEmptyContainers()
    {
        // Arrange
        var ipamConfig = new IpamConfigDto(
            Driver: "default",
            Config: Array.Empty<IpamPoolConfigDto>()
        );

        // Act
        var networkDetail = new NetworkDetailDto(
            Id: "empty-network-id",
            Name: "empty-network",
            Driver: "bridge",
            Scope: "local",
            Ipam: ipamConfig,
            Containers: new Dictionary<string, ContainerEndpointDto>(),
            Created: DateTime.UtcNow,
            Internal: false,
            Attachable: false,
            Ingress: false,
            Labels: new Dictionary<string, string>()
        );

        // Assert
        networkDetail.Containers.Should().BeEmpty();
        networkDetail.Labels.Should().BeEmpty();
        networkDetail.Ipam.Config.Should().BeEmpty();
    }

    /// <summary>
    /// 测试：不同网络驱动类型应正确表示
    /// Validates: Requirements 6.3
    /// </summary>
    [Theory]
    [InlineData("bridge", "local")]
    [InlineData("host", "local")]
    [InlineData("overlay", "swarm")]
    [InlineData("macvlan", "local")]
    [InlineData("none", "local")]
    public void NetworkDto_ShouldSupportDifferentDriverTypes(string driver, string scope)
    {
        // Arrange & Act
        var network = new NetworkDto(
            Id: "test-id",
            Name: $"{driver}-network",
            Driver: driver,
            Scope: scope,
            ContainerCount: 0,
            Created: DateTime.UtcNow
        );

        // Assert
        network.Driver.Should().Be(driver);
        network.Scope.Should().Be(scope);
    }

    #endregion

    #region 卷管理 DTO 测试

    /// <summary>
    /// 测试：VolumeDto 应正确创建并包含所有属性
    /// Validates: Requirements 7.1, 7.2
    /// </summary>
    [Fact]
    public void VolumeDto_ShouldCreateWithAllProperties()
    {
        // Arrange & Act
        var volume = new VolumeDto(
            Name: "my-data-volume",
            Driver: "local",
            Mountpoint: "/var/lib/docker/volumes/my-data-volume/_data",
            Size: 1073741824, // 1GB
            Created: DateTime.UtcNow,
            InUse: true
        );

        // Assert
        volume.Name.Should().Be("my-data-volume");
        volume.Driver.Should().Be("local");
        volume.Mountpoint.Should().Be("/var/lib/docker/volumes/my-data-volume/_data");
        volume.Size.Should().Be(1073741824);
        volume.Created.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        volume.InUse.Should().BeTrue();
    }

    /// <summary>
    /// 测试：VolumeDto 应正确表示未使用的卷
    /// Validates: Requirements 7.4
    /// </summary>
    [Fact]
    public void VolumeDto_ShouldRepresentUnusedVolume()
    {
        // Arrange & Act
        var volume = new VolumeDto(
            Name: "unused-volume",
            Driver: "local",
            Mountpoint: "/var/lib/docker/volumes/unused-volume/_data",
            Size: 0,
            Created: DateTime.UtcNow.AddDays(-30),
            InUse: false
        );

        // Assert
        volume.Name.Should().Be("unused-volume");
        volume.InUse.Should().BeFalse();
        volume.Size.Should().Be(0);
    }

    /// <summary>
    /// 测试：VolumeDetailDto 应正确创建并包含完整配置
    /// Validates: Requirements 7.5
    /// </summary>
    [Fact]
    public void VolumeDetailDto_ShouldCreateWithFullConfiguration()
    {
        // Arrange
        var labels = new Dictionary<string, string>
        {
            ["com.example.project"] = "nexus",
            ["com.example.environment"] = "production"
        };

        var options = new Dictionary<string, string>
        {
            ["type"] = "nfs",
            ["o"] = "addr=192.168.1.100,rw",
            ["device"] = ":/path/to/share"
        };

        var usedByContainers = new List<string>
        {
            "web-server",
            "database",
            "cache"
        };

        // Act
        var volumeDetail = new VolumeDetailDto(
            Name: "shared-data",
            Driver: "local",
            Mountpoint: "/var/lib/docker/volumes/shared-data/_data",
            Labels: labels,
            Scope: "local",
            Created: DateTime.UtcNow,
            Options: options,
            UsedByContainers: usedByContainers
        );

        // Assert
        volumeDetail.Name.Should().Be("shared-data");
        volumeDetail.Driver.Should().Be("local");
        volumeDetail.Mountpoint.Should().Be("/var/lib/docker/volumes/shared-data/_data");
        volumeDetail.Scope.Should().Be("local");
        
        // 验证标签
        volumeDetail.Labels.Should().HaveCount(2);
        volumeDetail.Labels.Should().ContainKey("com.example.project");
        volumeDetail.Labels["com.example.project"].Should().Be("nexus");
        
        // 验证选项
        volumeDetail.Options.Should().NotBeNull();
        volumeDetail.Options.Should().HaveCount(3);
        volumeDetail.Options!["type"].Should().Be("nfs");
        
        // 验证使用此卷的容器
        volumeDetail.UsedByContainers.Should().HaveCount(3);
        volumeDetail.UsedByContainers.Should().Contain("web-server");
        volumeDetail.UsedByContainers.Should().Contain("database");
        volumeDetail.UsedByContainers.Should().Contain("cache");
    }

    /// <summary>
    /// 测试：VolumeDetailDto 应正确处理空标签和选项
    /// Validates: Requirements 7.5
    /// </summary>
    [Fact]
    public void VolumeDetailDto_ShouldHandleEmptyLabelsAndOptions()
    {
        // Arrange & Act
        var volumeDetail = new VolumeDetailDto(
            Name: "simple-volume",
            Driver: "local",
            Mountpoint: "/var/lib/docker/volumes/simple-volume/_data",
            Labels: new Dictionary<string, string>(),
            Scope: "local",
            Created: DateTime.UtcNow,
            Options: null,
            UsedByContainers: Array.Empty<string>()
        );

        // Assert
        volumeDetail.Labels.Should().BeEmpty();
        volumeDetail.Options.Should().BeNull();
        volumeDetail.UsedByContainers.Should().BeEmpty();
    }

    /// <summary>
    /// 测试：CreateVolumeRequest 应正确创建带默认值
    /// Validates: Requirements 7.3
    /// </summary>
    [Fact]
    public void CreateVolumeRequest_ShouldCreateWithDefaults()
    {
        // Arrange & Act
        var request = new CreateVolumeRequest(Name: "test-volume");

        // Assert
        request.Name.Should().Be("test-volume");
        request.Driver.Should().Be("local"); // 默认值
        request.Labels.Should().BeNull();
        request.DriverOpts.Should().BeNull();
    }

    /// <summary>
    /// 测试：CreateVolumeRequest 应正确创建带完整配置
    /// Validates: Requirements 7.3
    /// </summary>
    [Fact]
    public void CreateVolumeRequest_ShouldCreateWithFullConfiguration()
    {
        // Arrange
        var labels = new Dictionary<string, string>
        {
            ["app"] = "nexus",
            ["tier"] = "storage"
        };

        var driverOpts = new Dictionary<string, string>
        {
            ["type"] = "tmpfs",
            ["device"] = "tmpfs",
            ["o"] = "size=100m,uid=1000"
        };

        // Act
        var request = new CreateVolumeRequest(
            Name: "tmpfs-volume",
            Driver: "local",
            Labels: labels,
            DriverOpts: driverOpts
        );

        // Assert
        request.Name.Should().Be("tmpfs-volume");
        request.Driver.Should().Be("local");
        request.Labels.Should().NotBeNull();
        request.Labels.Should().HaveCount(2);
        request.Labels!["app"].Should().Be("nexus");
        request.DriverOpts.Should().NotBeNull();
        request.DriverOpts.Should().HaveCount(3);
        request.DriverOpts!["type"].Should().Be("tmpfs");
    }

    /// <summary>
    /// 测试：CreateVolumeResult 应正确表示成功结果
    /// Validates: Requirements 7.3
    /// </summary>
    [Fact]
    public void CreateVolumeResult_ShouldRepresentSuccessResult()
    {
        // Arrange & Act
        var result = new CreateVolumeResult(
            Success: true,
            VolumeName: "new-volume",
            Message: "卷创建成功"
        );

        // Assert
        result.Success.Should().BeTrue();
        result.VolumeName.Should().Be("new-volume");
        result.Message.Should().Be("卷创建成功");
    }

    /// <summary>
    /// 测试：CreateVolumeResult 应正确表示失败结果
    /// Validates: Requirements 7.3
    /// </summary>
    [Fact]
    public void CreateVolumeResult_ShouldRepresentFailureResult()
    {
        // Arrange & Act
        var result = new CreateVolumeResult(
            Success: false,
            VolumeName: null,
            Message: "卷名称已存在"
        );

        // Assert
        result.Success.Should().BeFalse();
        result.VolumeName.Should().BeNull();
        result.Message.Should().Be("卷名称已存在");
    }

    /// <summary>
    /// 测试：不同卷驱动类型应正确表示
    /// Validates: Requirements 7.1
    /// </summary>
    [Theory]
    [InlineData("local")]
    [InlineData("nfs")]
    [InlineData("cifs")]
    [InlineData("tmpfs")]
    public void VolumeDto_ShouldSupportDifferentDriverTypes(string driver)
    {
        // Arrange & Act
        var volume = new VolumeDto(
            Name: $"{driver}-volume",
            Driver: driver,
            Mountpoint: $"/var/lib/docker/volumes/{driver}-volume/_data",
            Size: 0,
            Created: DateTime.UtcNow,
            InUse: false
        );

        // Assert
        volume.Driver.Should().Be(driver);
        volume.Name.Should().Be($"{driver}-volume");
    }

    /// <summary>
    /// 测试：VolumeDetailDto 应正确表示多个容器使用同一卷
    /// Validates: Requirements 7.5
    /// </summary>
    [Fact]
    public void VolumeDetailDto_ShouldRepresentMultipleContainersUsingSameVolume()
    {
        // Arrange
        var usedByContainers = new List<string>
        {
            "app-1",
            "app-2",
            "app-3",
            "worker-1",
            "worker-2"
        };

        // Act
        var volumeDetail = new VolumeDetailDto(
            Name: "shared-config",
            Driver: "local",
            Mountpoint: "/var/lib/docker/volumes/shared-config/_data",
            Labels: new Dictionary<string, string>(),
            Scope: "local",
            Created: DateTime.UtcNow,
            Options: null,
            UsedByContainers: usedByContainers
        );

        // Assert
        volumeDetail.UsedByContainers.Should().HaveCount(5);
        volumeDetail.UsedByContainers.Should().Contain("app-1");
        volumeDetail.UsedByContainers.Should().Contain("worker-2");
    }

    /// <summary>
    /// 测试：VolumeDto 应正确处理大容量卷
    /// Validates: Requirements 7.2
    /// </summary>
    [Fact]
    public void VolumeDto_ShouldHandleLargeVolumeSize()
    {
        // Arrange - 1TB 大小
        var oneTerabyte = 1099511627776L;

        // Act
        var volume = new VolumeDto(
            Name: "large-data-volume",
            Driver: "local",
            Mountpoint: "/var/lib/docker/volumes/large-data-volume/_data",
            Size: oneTerabyte,
            Created: DateTime.UtcNow,
            InUse: true
        );

        // Assert
        volume.Size.Should().Be(oneTerabyte);
        volume.Size.Should().BeGreaterThan(0);
    }

    #endregion

    #region 镜像搜索 DTO 测试

    /// <summary>
    /// 测试：ImageSearchResultDto 应正确创建并包含所有属性
    /// Validates: Requirements 5.1, 5.2
    /// </summary>
    [Fact]
    public void ImageSearchResultDto_ShouldCreateWithAllProperties()
    {
        // Arrange & Act
        var searchResult = new ImageSearchResultDto(
            Name: "nginx",
            Description: "Official build of Nginx.",
            StarCount: 18500,
            IsOfficial: true,
            IsAutomated: false
        );

        // Assert
        searchResult.Name.Should().Be("nginx");
        searchResult.Description.Should().Be("Official build of Nginx.");
        searchResult.StarCount.Should().Be(18500);
        searchResult.IsOfficial.Should().BeTrue();
        searchResult.IsAutomated.Should().BeFalse();
    }

    /// <summary>
    /// 测试：ImageSearchResultDto 应正确表示官方镜像
    /// Validates: Requirements 5.2
    /// </summary>
    [Fact]
    public void ImageSearchResultDto_ShouldRepresentOfficialImage()
    {
        // Arrange & Act
        var officialImage = new ImageSearchResultDto(
            Name: "redis",
            Description: "Redis is an open source key-value store that functions as a data structure server.",
            StarCount: 12000,
            IsOfficial: true,
            IsAutomated: false
        );

        // Assert
        officialImage.IsOfficial.Should().BeTrue();
        officialImage.Name.Should().Be("redis");
        officialImage.StarCount.Should().BeGreaterThan(0);
    }

    /// <summary>
    /// 测试：ImageSearchResultDto 应正确表示社区镜像
    /// Validates: Requirements 5.2
    /// </summary>
    [Fact]
    public void ImageSearchResultDto_ShouldRepresentCommunityImage()
    {
        // Arrange & Act
        var communityImage = new ImageSearchResultDto(
            Name: "bitnami/nginx",
            Description: "Bitnami nginx Docker Image",
            StarCount: 150,
            IsOfficial: false,
            IsAutomated: true
        );

        // Assert
        communityImage.IsOfficial.Should().BeFalse();
        communityImage.IsAutomated.Should().BeTrue();
        communityImage.Name.Should().Contain("/");
    }

    /// <summary>
    /// 测试：ImageSearchResultDto 应正确处理空描述
    /// Validates: Requirements 5.2
    /// </summary>
    [Fact]
    public void ImageSearchResultDto_ShouldHandleEmptyDescription()
    {
        // Arrange & Act
        var imageWithNoDescription = new ImageSearchResultDto(
            Name: "some-image",
            Description: "",
            StarCount: 0,
            IsOfficial: false,
            IsAutomated: false
        );

        // Assert
        imageWithNoDescription.Description.Should().BeEmpty();
        imageWithNoDescription.StarCount.Should().Be(0);
    }

    /// <summary>
    /// 测试：ImageSearchResultDto 应正确处理高星标数
    /// Validates: Requirements 5.2
    /// </summary>
    [Fact]
    public void ImageSearchResultDto_ShouldHandleHighStarCount()
    {
        // Arrange & Act
        var popularImage = new ImageSearchResultDto(
            Name: "ubuntu",
            Description: "Ubuntu is a Debian-based Linux operating system based on free software.",
            StarCount: 16000,
            IsOfficial: true,
            IsAutomated: false
        );

        // Assert
        popularImage.StarCount.Should().BeGreaterThan(10000);
        popularImage.IsOfficial.Should().BeTrue();
    }

    /// <summary>
    /// 测试：ImageSearchResultDto 应正确表示自动构建镜像
    /// Validates: Requirements 5.2
    /// </summary>
    [Fact]
    public void ImageSearchResultDto_ShouldRepresentAutomatedBuildImage()
    {
        // Arrange & Act
        var automatedImage = new ImageSearchResultDto(
            Name: "jwilder/nginx-proxy",
            Description: "Automated Nginx reverse proxy for docker containers",
            StarCount: 8500,
            IsOfficial: false,
            IsAutomated: true
        );

        // Assert
        automatedImage.IsAutomated.Should().BeTrue();
        automatedImage.IsOfficial.Should().BeFalse();
    }

    /// <summary>
    /// 测试：多个搜索结果应正确排序（按星标数）
    /// Validates: Requirements 5.1, 5.2
    /// </summary>
    [Fact]
    public void ImageSearchResults_ShouldBeSortableByStarCount()
    {
        // Arrange
        var results = new List<ImageSearchResultDto>
        {
            new ImageSearchResultDto("image-a", "Description A", 100, false, false),
            new ImageSearchResultDto("image-b", "Description B", 5000, true, false),
            new ImageSearchResultDto("image-c", "Description C", 500, false, true),
            new ImageSearchResultDto("image-d", "Description D", 10000, true, false)
        };

        // Act
        var sortedResults = results.OrderByDescending(r => r.StarCount).ToList();

        // Assert
        sortedResults[0].Name.Should().Be("image-d");
        sortedResults[0].StarCount.Should().Be(10000);
        sortedResults[1].Name.Should().Be("image-b");
        sortedResults[2].Name.Should().Be("image-c");
        sortedResults[3].Name.Should().Be("image-a");
    }

    /// <summary>
    /// 测试：搜索结果应能按官方镜像筛选
    /// Validates: Requirements 5.2
    /// </summary>
    [Fact]
    public void ImageSearchResults_ShouldBeFilterableByOfficialStatus()
    {
        // Arrange
        var results = new List<ImageSearchResultDto>
        {
            new ImageSearchResultDto("nginx", "Official Nginx", 18000, true, false),
            new ImageSearchResultDto("bitnami/nginx", "Bitnami Nginx", 200, false, true),
            new ImageSearchResultDto("redis", "Official Redis", 12000, true, false),
            new ImageSearchResultDto("custom/redis", "Custom Redis", 50, false, false)
        };

        // Act
        var officialImages = results.Where(r => r.IsOfficial).ToList();
        var communityImages = results.Where(r => !r.IsOfficial).ToList();

        // Assert
        officialImages.Should().HaveCount(2);
        officialImages.Should().OnlyContain(r => r.IsOfficial);
        communityImages.Should().HaveCount(2);
        communityImages.Should().OnlyContain(r => !r.IsOfficial);
    }

    /// <summary>
    /// 测试：搜索结果应能按名称搜索
    /// Validates: Requirements 5.1
    /// </summary>
    [Fact]
    public void ImageSearchResults_ShouldBeSearchableByName()
    {
        // Arrange
        var results = new List<ImageSearchResultDto>
        {
            new ImageSearchResultDto("nginx", "Official Nginx", 18000, true, false),
            new ImageSearchResultDto("nginx-proxy", "Nginx Proxy", 8000, false, true),
            new ImageSearchResultDto("redis", "Official Redis", 12000, true, false),
            new ImageSearchResultDto("nginx-ingress", "Nginx Ingress Controller", 5000, false, false)
        };

        // Act
        var searchTerm = "nginx";
        var filteredResults = results.Where(r => 
            r.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
            r.Description.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
        ).ToList();

        // Assert
        filteredResults.Should().HaveCount(3);
        filteredResults.Should().OnlyContain(r => 
            r.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
            r.Description.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
        );
    }

    /// <summary>
    /// 测试：ImageSearchResultDto 应正确处理特殊字符的镜像名称
    /// Validates: Requirements 5.1
    /// </summary>
    [Fact]
    public void ImageSearchResultDto_ShouldHandleSpecialCharactersInName()
    {
        // Arrange & Act
        var imageWithSpecialName = new ImageSearchResultDto(
            Name: "library/node",
            Description: "Node.js is a JavaScript-based platform for server-side and networking applications.",
            StarCount: 13000,
            IsOfficial: true,
            IsAutomated: false
        );

        // Assert
        imageWithSpecialName.Name.Should().Contain("/");
        imageWithSpecialName.Name.Should().Be("library/node");
    }

    /// <summary>
    /// 测试：ImageSearchResultDto 应正确处理长描述
    /// Validates: Requirements 5.2
    /// </summary>
    [Fact]
    public void ImageSearchResultDto_ShouldHandleLongDescription()
    {
        // Arrange
        var longDescription = new string('A', 500) + " This is a very long description for testing purposes.";

        // Act
        var imageWithLongDescription = new ImageSearchResultDto(
            Name: "test-image",
            Description: longDescription,
            StarCount: 100,
            IsOfficial: false,
            IsAutomated: false
        );

        // Assert
        imageWithLongDescription.Description.Should().HaveLength(longDescription.Length);
        imageWithLongDescription.Description.Should().StartWith("AAAA");
    }

    #endregion

    #region 批量操作 DTO 测试

    /// <summary>
    /// 测试：BatchContainerOperationRequest 应正确创建并包含所有属性
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationRequest_ShouldCreateWithAllProperties()
    {
        // Arrange
        var containerIds = new List<string>
        {
            "container-1",
            "container-2",
            "container-3"
        }.AsReadOnly();

        // Act
        var request = new BatchContainerOperationRequest(
            ContainerIds: containerIds,
            Operation: "start"
        );

        // Assert
        request.ContainerIds.Should().HaveCount(3);
        request.ContainerIds.Should().Contain("container-1");
        request.ContainerIds.Should().Contain("container-2");
        request.ContainerIds.Should().Contain("container-3");
        request.Operation.Should().Be("start");
    }

    /// <summary>
    /// 测试：BatchContainerOperationRequest 应支持所有有效操作类型
    /// Validates: Requirements 8.6
    /// </summary>
    [Theory]
    [InlineData("start")]
    [InlineData("stop")]
    [InlineData("restart")]
    [InlineData("remove")]
    public void BatchContainerOperationRequest_ShouldSupportAllValidOperations(string operation)
    {
        // Arrange
        var containerIds = new List<string> { "container-1" }.AsReadOnly();

        // Act
        var request = new BatchContainerOperationRequest(
            ContainerIds: containerIds,
            Operation: operation
        );

        // Assert
        request.Operation.Should().Be(operation);
        request.ContainerIds.Should().HaveCount(1);
    }

    /// <summary>
    /// 测试：BatchContainerOperationRequest 应正确处理空容器列表
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationRequest_ShouldHandleEmptyContainerList()
    {
        // Arrange & Act
        var request = new BatchContainerOperationRequest(
            ContainerIds: Array.Empty<string>(),
            Operation: "start"
        );

        // Assert
        request.ContainerIds.Should().BeEmpty();
        request.Operation.Should().Be("start");
    }

    /// <summary>
    /// 测试：BatchContainerOperationRequest 应正确处理大量容器
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationRequest_ShouldHandleLargeContainerList()
    {
        // Arrange
        var containerIds = Enumerable.Range(1, 100)
            .Select(i => $"container-{i}")
            .ToList()
            .AsReadOnly();

        // Act
        var request = new BatchContainerOperationRequest(
            ContainerIds: containerIds,
            Operation: "stop"
        );

        // Assert
        request.ContainerIds.Should().HaveCount(100);
        request.ContainerIds.First().Should().Be("container-1");
        request.ContainerIds.Last().Should().Be("container-100");
    }

    /// <summary>
    /// 测试：BatchContainerOperationResult 应正确创建成功结果
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationResult_ShouldCreateSuccessResult()
    {
        // Arrange
        var results = new List<ContainerOperationResultItem>
        {
            new ContainerOperationResultItem("id-1", "container-1", true, "容器已启动"),
            new ContainerOperationResultItem("id-2", "container-2", true, "容器已启动"),
            new ContainerOperationResultItem("id-3", "container-3", true, "容器已启动")
        }.AsReadOnly();

        // Act
        var batchResult = new BatchContainerOperationResult(
            Success: true,
            TotalCount: 3,
            SuccessCount: 3,
            FailedCount: 0,
            Results: results
        );

        // Assert
        batchResult.Success.Should().BeTrue();
        batchResult.TotalCount.Should().Be(3);
        batchResult.SuccessCount.Should().Be(3);
        batchResult.FailedCount.Should().Be(0);
        batchResult.Results.Should().HaveCount(3);
        batchResult.Results.Should().OnlyContain(r => r.Success);
    }

    /// <summary>
    /// 测试：BatchContainerOperationResult 应正确创建部分成功结果
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationResult_ShouldCreatePartialSuccessResult()
    {
        // Arrange
        var results = new List<ContainerOperationResultItem>
        {
            new ContainerOperationResultItem("id-1", "container-1", true, "容器已停止"),
            new ContainerOperationResultItem("id-2", "container-2", false, "容器不存在"),
            new ContainerOperationResultItem("id-3", "container-3", true, "容器已停止")
        }.AsReadOnly();

        // Act
        var batchResult = new BatchContainerOperationResult(
            Success: false,
            TotalCount: 3,
            SuccessCount: 2,
            FailedCount: 1,
            Results: results
        );

        // Assert
        batchResult.Success.Should().BeFalse();
        batchResult.TotalCount.Should().Be(3);
        batchResult.SuccessCount.Should().Be(2);
        batchResult.FailedCount.Should().Be(1);
        batchResult.Results.Should().HaveCount(3);
        batchResult.Results.Count(r => r.Success).Should().Be(2);
        batchResult.Results.Count(r => !r.Success).Should().Be(1);
    }

    /// <summary>
    /// 测试：BatchContainerOperationResult 应正确创建全部失败结果
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationResult_ShouldCreateAllFailedResult()
    {
        // Arrange
        var results = new List<ContainerOperationResultItem>
        {
            new ContainerOperationResultItem("id-1", "container-1", false, "容器不存在"),
            new ContainerOperationResultItem("id-2", "container-2", false, "权限不足"),
            new ContainerOperationResultItem("id-3", "container-3", false, "容器正在运行")
        }.AsReadOnly();

        // Act
        var batchResult = new BatchContainerOperationResult(
            Success: false,
            TotalCount: 3,
            SuccessCount: 0,
            FailedCount: 3,
            Results: results
        );

        // Assert
        batchResult.Success.Should().BeFalse();
        batchResult.TotalCount.Should().Be(3);
        batchResult.SuccessCount.Should().Be(0);
        batchResult.FailedCount.Should().Be(3);
        batchResult.Results.Should().OnlyContain(r => !r.Success);
    }

    /// <summary>
    /// 测试：BatchContainerOperationResult 应正确处理空结果列表
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationResult_ShouldHandleEmptyResults()
    {
        // Arrange & Act
        var batchResult = new BatchContainerOperationResult(
            Success: false,
            TotalCount: 0,
            SuccessCount: 0,
            FailedCount: 0,
            Results: Array.Empty<ContainerOperationResultItem>()
        );

        // Assert
        batchResult.Success.Should().BeFalse();
        batchResult.TotalCount.Should().Be(0);
        batchResult.SuccessCount.Should().Be(0);
        batchResult.FailedCount.Should().Be(0);
        batchResult.Results.Should().BeEmpty();
    }

    /// <summary>
    /// 测试：ContainerOperationResultItem 应正确创建成功项
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void ContainerOperationResultItem_ShouldCreateSuccessItem()
    {
        // Arrange & Act
        var item = new ContainerOperationResultItem(
            ContainerId: "abc123def456",
            ContainerName: "my-nginx",
            Success: true,
            Message: "容器已成功启动"
        );

        // Assert
        item.ContainerId.Should().Be("abc123def456");
        item.ContainerName.Should().Be("my-nginx");
        item.Success.Should().BeTrue();
        item.Message.Should().Be("容器已成功启动");
    }

    /// <summary>
    /// 测试：ContainerOperationResultItem 应正确创建失败项
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void ContainerOperationResultItem_ShouldCreateFailedItem()
    {
        // Arrange & Act
        var item = new ContainerOperationResultItem(
            ContainerId: "xyz789",
            ContainerName: "old-container",
            Success: false,
            Message: "容器不存在或已被删除"
        );

        // Assert
        item.ContainerId.Should().Be("xyz789");
        item.ContainerName.Should().Be("old-container");
        item.Success.Should().BeFalse();
        item.Message.Should().Be("容器不存在或已被删除");
    }

    /// <summary>
    /// 测试：ContainerOperationResultItem 应正确处理空消息
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void ContainerOperationResultItem_ShouldHandleNullMessage()
    {
        // Arrange & Act
        var item = new ContainerOperationResultItem(
            ContainerId: "container-id",
            ContainerName: "container-name",
            Success: true,
            Message: null
        );

        // Assert
        item.Message.Should().BeNull();
        item.Success.Should().BeTrue();
    }

    /// <summary>
    /// 测试：ContainerOperationResultItem 应正确处理空容器名称
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void ContainerOperationResultItem_ShouldHandleEmptyContainerName()
    {
        // Arrange & Act
        var item = new ContainerOperationResultItem(
            ContainerId: "unknown-id",
            ContainerName: string.Empty,
            Success: false,
            Message: "无法获取容器信息"
        );

        // Assert
        item.ContainerName.Should().BeEmpty();
        item.ContainerId.Should().Be("unknown-id");
    }

    /// <summary>
    /// 测试：批量操作结果应能按成功状态筛选
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationResult_ShouldBeFilterableBySuccessStatus()
    {
        // Arrange
        var results = new List<ContainerOperationResultItem>
        {
            new ContainerOperationResultItem("id-1", "web-1", true, "已启动"),
            new ContainerOperationResultItem("id-2", "web-2", false, "启动失败"),
            new ContainerOperationResultItem("id-3", "db-1", true, "已启动"),
            new ContainerOperationResultItem("id-4", "cache-1", false, "镜像不存在"),
            new ContainerOperationResultItem("id-5", "worker-1", true, "已启动")
        }.AsReadOnly();

        var batchResult = new BatchContainerOperationResult(
            Success: false,
            TotalCount: 5,
            SuccessCount: 3,
            FailedCount: 2,
            Results: results
        );

        // Act
        var successfulItems = batchResult.Results.Where(r => r.Success).ToList();
        var failedItems = batchResult.Results.Where(r => !r.Success).ToList();

        // Assert
        successfulItems.Should().HaveCount(3);
        failedItems.Should().HaveCount(2);
        successfulItems.Should().OnlyContain(r => r.Success);
        failedItems.Should().OnlyContain(r => !r.Success);
    }

    /// <summary>
    /// 测试：批量操作结果计数应与结果列表一致
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationResult_CountsShouldMatchResultsList()
    {
        // Arrange
        var results = new List<ContainerOperationResultItem>
        {
            new ContainerOperationResultItem("id-1", "c1", true, null),
            new ContainerOperationResultItem("id-2", "c2", true, null),
            new ContainerOperationResultItem("id-3", "c3", false, "错误"),
            new ContainerOperationResultItem("id-4", "c4", true, null),
            new ContainerOperationResultItem("id-5", "c5", false, "错误")
        }.AsReadOnly();

        // Act
        var successCount = results.Count(r => r.Success);
        var failedCount = results.Count(r => !r.Success);
        var totalCount = results.Count;

        var batchResult = new BatchContainerOperationResult(
            Success: failedCount == 0,
            TotalCount: totalCount,
            SuccessCount: successCount,
            FailedCount: failedCount,
            Results: results
        );

        // Assert
        batchResult.TotalCount.Should().Be(batchResult.Results.Count);
        batchResult.SuccessCount.Should().Be(batchResult.Results.Count(r => r.Success));
        batchResult.FailedCount.Should().Be(batchResult.Results.Count(r => !r.Success));
        (batchResult.SuccessCount + batchResult.FailedCount).Should().Be(batchResult.TotalCount);
    }

    /// <summary>
    /// 测试：批量删除操作请求应正确创建
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationRequest_ShouldCreateRemoveOperation()
    {
        // Arrange
        var containerIds = new List<string>
        {
            "old-container-1",
            "old-container-2",
            "temp-container"
        }.AsReadOnly();

        // Act
        var request = new BatchContainerOperationRequest(
            ContainerIds: containerIds,
            Operation: "remove"
        );

        // Assert
        request.Operation.Should().Be("remove");
        request.ContainerIds.Should().HaveCount(3);
        request.ContainerIds.Should().Contain("temp-container");
    }

    /// <summary>
    /// 测试：批量重启操作请求应正确创建
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationRequest_ShouldCreateRestartOperation()
    {
        // Arrange
        var containerIds = new List<string>
        {
            "web-server",
            "api-server",
            "worker"
        }.AsReadOnly();

        // Act
        var request = new BatchContainerOperationRequest(
            ContainerIds: containerIds,
            Operation: "restart"
        );

        // Assert
        request.Operation.Should().Be("restart");
        request.ContainerIds.Should().HaveCount(3);
    }

    /// <summary>
    /// 测试：批量操作结果应正确表示单个容器操作
    /// Validates: Requirements 8.6
    /// </summary>
    [Fact]
    public void BatchContainerOperationResult_ShouldHandleSingleContainerOperation()
    {
        // Arrange
        var results = new List<ContainerOperationResultItem>
        {
            new ContainerOperationResultItem("single-id", "single-container", true, "操作成功")
        }.AsReadOnly();

        // Act
        var batchResult = new BatchContainerOperationResult(
            Success: true,
            TotalCount: 1,
            SuccessCount: 1,
            FailedCount: 0,
            Results: results
        );

        // Assert
        batchResult.Success.Should().BeTrue();
        batchResult.TotalCount.Should().Be(1);
        batchResult.SuccessCount.Should().Be(1);
        batchResult.FailedCount.Should().Be(0);
        batchResult.Results.Should().ContainSingle();
        batchResult.Results.First().ContainerName.Should().Be("single-container");
    }

    #endregion
}