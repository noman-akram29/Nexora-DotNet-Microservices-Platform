namespace CommonService.Caching;

public interface ICacheService
{
    /// <summary>Get data from Cache by Key, automatically deserialize to type T</summary>
    Task<T?> GetAsync<T>(string key);
    
    /// <summary>Save data to Cache, automatically serialize Object to Json</summary>
    Task SetAsync<T>(string key, T data, TimeSpan? absoluteExpireTime = null, TimeSpan? slidingExpireTime = null);
    
    /// <summary>Delete Cache by Key</summary>
    Task RemoveAsync(string key);
}
