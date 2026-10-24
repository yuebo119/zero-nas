using FluentAssertions;
using Nexus.Core.Entities;
using Nexus.Infrastructure.Data;

namespace Nexus.Tests.Integration.Repositories;

/// <summary>
/// 显式更新方法的持久化回归。
///
/// 背景：PalORM 没有变更跟踪，仓库里原来的 SaveChangesAsync 是空实现，
/// 服务层改完实体属性再调用它等于静默丢写（Compose 状态/版本、AI 人物名、
/// 人脸 PersonId、环境变量都受影响）。这里锁定显式 Update 方法真的落库。
/// </summary>
public class RepositoryUpdatePersistenceTests : RepositoryTestBase
{
    [Fact]
    public async Task UpdateImageEmbeddingAsync_ShouldPersistEmbedding()
    {
        // 重新处理照片时旧实现只改属性不落库（也没有 Update 方法），
        // 重算出的 CLIP 向量永远不生效，语义搜索一直用旧向量。
        var repository = new AIRepository(PalormPool);
        var embedding = new ImageEmbedding { FileId = "file-emb-1", Embedding = "[1,0]" };
        await repository.AddImageEmbeddingAsync(embedding);

        embedding.Embedding = "[0,1]";
        await repository.UpdateImageEmbeddingAsync(embedding);

        var reloaded = await repository.GetImageEmbeddingByFileIdAsync("file-emb-1");
        reloaded!.Embedding.Should().Be("[0,1]");
    }

    [Fact]
    public async Task UpdatePersonAsync_ShouldPersistName()
    {
        var repository = new AIRepository(PalormPool);
        var person = new Person { OwnerId = "owner-1", Name = "old" };
        await repository.AddPersonAsync(person);

        person.Name = "new-name";
        await repository.UpdatePersonAsync(person);

        var reloaded = await repository.GetPersonByIdAsync(person.Id);
        reloaded!.Name.Should().Be("new-name");
    }

    [Fact]
    public async Task UpdateFacesAsync_ShouldPersistPersonAssignments()
    {
        var repository = new AIRepository(PalormPool);
        var face1 = new Face { PhotoId = "photo-1", PersonId = null };
        var face2 = new Face { PhotoId = "photo-2", PersonId = null };
        await repository.AddFaceAsync(face1);
        await repository.AddFaceAsync(face2);

        face1.PersonId = "person-a";
        face2.PersonId = "person-b";
        await repository.UpdateFacesAsync([face1, face2]);

        var reloaded1 = (await repository.GetFacesByPhotoIdAsync("photo-1")).Single();
        var reloaded2 = (await repository.GetFacesByPhotoIdAsync("photo-2")).Single();
        reloaded1.PersonId.Should().Be("person-a");
        reloaded2.PersonId.Should().Be("person-b");
    }

    [Fact]
    public async Task UpdateEnvironmentAsync_ShouldPersistValue()
    {
        var repository = new ComposeRepository(PalormPool);
        var project = new ComposeProject
        {
            Name = "proj-" + Guid.NewGuid().ToString("N")[..8],
            ComposeContent = "services: {}",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await repository.AddProjectAsync(project);

        var env = new ComposeEnvironment
        {
            ProjectId = project.Id,
            Key = "TOKEN",
            Value = "old",
            IsSensitive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await repository.AddEnvironmentAsync(env);

        env.Value = "new";
        env.UpdatedAt = DateTime.UtcNow;
        await repository.UpdateEnvironmentAsync(env);

        var reloaded = await repository.GetEnvironmentByKeyAsync(project.Id, "TOKEN");
        reloaded!.Value.Should().Be("new");
    }

    [Fact]
    public async Task UpdateProjectAsync_ShouldPersistStatusAndVersion()
    {
        var repository = new ComposeRepository(PalormPool);
        var project = new ComposeProject
        {
            Name = "proj-" + Guid.NewGuid().ToString("N")[..8],
            ComposeContent = "services: {}",
            Status = "stopped",
            CurrentVersion = 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await repository.AddProjectAsync(project);

        project.Status = "running";
        project.CurrentVersion = 2;
        await repository.UpdateProjectAsync(project);

        var reloaded = await repository.GetProjectByIdAsync(project.Id);
        reloaded!.Status.Should().Be("running");
        reloaded.CurrentVersion.Should().Be(2);
    }
}