using App.StartUp.Options;
using App.StartUp.Services;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using StackExchange.Redis.Extensions.Core.Configuration;

namespace UnitTest;

/// <summary>
/// The settings under "Cache" have to arrive in the options that the Redis client connects with.
/// </summary>
public class CacheServiceTests
{
  private static Dictionary<string, ConfigurationOptions> OptionsFor(
    Dictionary<string, string?> settings
  )
  {
    var caches = new ConfigurationBuilder()
      .AddInMemoryCollection(settings)
      .Build()
      .GetSection(CacheOption.Key)
      .Get<Dictionary<string, CacheOption>>()!;

    using var provider = new ServiceCollection().AddCache(caches).BuildServiceProvider();
    return provider
      .GetRequiredService<IEnumerable<RedisConfiguration>>()
      .ToDictionary(x => x.Name!, x => x.ConfigurationOptions);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(7)]
  public void AddCache_ConnectRetry_ArrivesInRedisOptions(int retries)
  {
    var options = OptionsFor(
      new()
      {
        ["Cache:Main:Endpoints:0"] = "localhost:6379",
        ["Cache:Main:ConnectRetry"] = retries.ToString(),
      }
    );

    options["Main"].ConnectRetry.Should().Be(retries);
  }

  [Fact]
  public void AddCache_ConnectRetry_IsSeparateForEachCache()
  {
    var options = OptionsFor(
      new()
      {
        ["Cache:First:Endpoints:0"] = "first:6379",
        ["Cache:First:ConnectRetry"] = "1",
        ["Cache:Second:Endpoints:0"] = "second:6379",
        ["Cache:Second:ConnectRetry"] = "9",
      }
    );

    options["First"].ConnectRetry.Should().Be(1);
    options["Second"].ConnectRetry.Should().Be(9);
  }

  [Fact]
  public void AddCache_OtherSettings_StillArriveInRedisOptions()
  {
    var options = OptionsFor(
      new()
      {
        ["Cache:Main:Endpoints:0"] = "one:6379",
        ["Cache:Main:Endpoints:1"] = "two:6380",
        ["Cache:Main:User"] = "app",
        ["Cache:Main:Password"] = "example",
        ["Cache:Main:SSL"] = "true",
        ["Cache:Main:AllowAdmin"] = "true",
        ["Cache:Main:AbortConnect"] = "false",
        ["Cache:Main:ConnectTimeout"] = "1234",
        ["Cache:Main:SyncTimeout"] = "2345",
        ["Cache:Main:ConnectRetry"] = "7",
      }
    )["Main"];

    options.EndPoints.Select(x => x.ToString()).Should().HaveCount(2);
    options.User.Should().Be("app");
    options.Password.Should().Be("example");
    options.Ssl.Should().BeTrue();
    options.AllowAdmin.Should().BeTrue();
    options.AbortOnConnectFail.Should().BeFalse();
    options.ConnectTimeout.Should().Be(1234);
    options.SyncTimeout.Should().Be(2345);
    // The timeouts build the options again, so this fails when they are set after the retry.
    options.ConnectRetry.Should().Be(7);
  }
}
