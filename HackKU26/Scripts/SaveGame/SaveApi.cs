using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Godot;
using Newtonsoft.Json;

/// <summary>
/// Three save slots.
/// <list type="bullet">
/// <item><b>Backend mode</b> — Set env <c>HACKKU_SAVE_API</c> to your server base URL (e.g. <c>http://127.0.0.1:8000</c> or your droplet).
/// Saves <b>must</b> succeed on the server (POST). Loads use GET;404 = empty slot.
/// After a successful server round-trip, a copy is cached under <c>user://hackku_slot_{n}.json</c> for recovery if the network drops during load.</item>
/// <item><b>Local-only</b> — Leave <c>HACKKU_SAVE_API</c> unset: only writes files under <c>user://</c>.</item>
/// </list>
/// </summary>
public static class SaveApi
{
	private static readonly System.Net.Http.HttpClient Http =
		new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(30) };

	static string LocalPath(int slot) => $"user://hackku_slot_{slot}.json";

	/// <summary>When true, the backend is the source of truth (POST required to save).</summary>
	public static bool UseBackend =>
		!string.IsNullOrEmpty((OS.GetEnvironment("HACKKU_SAVE_API") ?? "").Trim());

	public static string GetBackendBaseUrl() =>
		(OS.GetEnvironment("HACKKU_SAVE_API") ?? "").Trim().TrimEnd('/');

	public static string GetApiKey() =>
		(OS.GetEnvironment("HACKKU_SAVE_API_KEY") ?? "").Trim();

	public static string GetOrCreatePlayerId()
	{
		const string path = "user://hackku_player_id.txt";
		if (FileAccess.FileExists(path))
		{
			using var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
			string id = f.GetAsText().Trim();
			if (!string.IsNullOrEmpty(id)) return id;
		}

		string guid = Guid.NewGuid().ToString("N");
		using var w = FileAccess.Open(path, FileAccess.ModeFlags.Write);
		w.StoreString(guid);
		return guid;
	}

	static GameSaveData LoadLocal(int slot)
	{
		string path = LocalPath(slot);
		if (!FileAccess.FileExists(path)) return null;
		try
		{
			using var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
			return JsonConvert.DeserializeObject<GameSaveData>(f.GetAsText());
		}
		catch (Exception e)
		{
			GD.PrintErr($"SaveApi local load: {e.Message}");
			return null;
		}
	}

	static void SaveLocalCache(int slot, GameSaveData data)
	{
		try
		{
			string json = JsonConvert.SerializeObject(data, Formatting.Indented);
			using var w = FileAccess.Open(LocalPath(slot), FileAccess.ModeFlags.Write);
			w.StoreString(json);
		}
		catch (Exception e)
		{
			GD.PrintErr($"SaveApi local cache: {e.Message}");
		}
	}

	/// <summary>Backend GET when configured; 404 = new game. On HTTP/network errors, tries local cache.</summary>
	public static async Task<GameSaveData> LoadSlotAsync(int slot)
	{
		if (slot is < 1 or > 3) return null;

		if (!UseBackend)
			return LoadLocal(slot);

		string pid = GetOrCreatePlayerId();
		string url = $"{GetBackendBaseUrl()}/api/players/{Uri.EscapeDataString(pid)}/slots/{slot}";
		try
		{
			using var req = new HttpRequestMessage(HttpMethod.Get, url);
			string key = GetApiKey();
			if (!string.IsNullOrEmpty(key))
				req.Headers.Add("X-API-Key", key);

			var resp = await Http.SendAsync(req);
			string body = await resp.Content.ReadAsStringAsync();
			if (resp.StatusCode == HttpStatusCode.NotFound)
				return null;
			if (resp.IsSuccessStatusCode)
			{
				var data = JsonConvert.DeserializeObject<GameSaveData>(body);
				if (data != null)
					SaveLocalCache(slot, data);
				return data;
			}
			GD.PrintErr($"SaveApi load HTTP {(int)resp.StatusCode} — {body}. Trying local cache.");
		}
		catch (Exception e)
		{
			GD.PrintErr($"SaveApi load: {e.Message}. Trying local cache.");
		}

		return LoadLocal(slot);
	}

	/// <summary>Backend POST must succeed when <see cref="UseBackend"/>; otherwise writes local file only.</summary>
	public static async Task<bool> SaveSlotAsync(int slot, GameSaveData data)
	{
		if (slot is < 1 or > 3) return false;

		if (!UseBackend)
			return SaveLocalOnly(slot, data);

		string pid = GetOrCreatePlayerId();
		string url = $"{GetBackendBaseUrl()}/api/players/{Uri.EscapeDataString(pid)}/slots/{slot}";
		try
		{
			string json = JsonConvert.SerializeObject(data);
			using var req = new HttpRequestMessage(HttpMethod.Post, url);
			req.Content = new StringContent(json, Encoding.UTF8, "application/json");
			string key = GetApiKey();
			if (!string.IsNullOrEmpty(key))
				req.Headers.Add("X-API-Key", key);

			var resp = await Http.SendAsync(req);
			string body = await resp.Content.ReadAsStringAsync();
			if (!resp.IsSuccessStatusCode)
			{
				GD.PrintErr($"SaveApi save failed HTTP {(int)resp.StatusCode} POST {url} — {body}");
				return false;
			}
			SaveLocalCache(slot, data);
			return true;
		}
		catch (Exception e)
		{
			GD.PrintErr($"SaveApi save: {e.Message}");
			return false;
		}
	}

	static bool SaveLocalOnly(int slot, GameSaveData data)
	{
		try
		{
			string json = JsonConvert.SerializeObject(data, Formatting.Indented);
			using var w = FileAccess.Open(LocalPath(slot), FileAccess.ModeFlags.Write);
			w.StoreString(json);
			return true;
		}
		catch (Exception e)
		{
			GD.PrintErr($"SaveApi local save: {e.Message}");
			return false;
		}
	}

	static void DeleteLocalFile(int slot)
	{
		string name = $"hackku_slot_{slot}.json";
		string userPath = $"user://{name}";
		if (!FileAccess.FileExists(userPath)) return;
		var dir = DirAccess.Open("user://");
		if (dir != null)
			dir.Remove(name);
	}

	/// <summary>Deletes server row first (if backend), then local cache. Local kept if server delete fails.</summary>
	public static async Task<bool> DeleteSlotAsync(int slot)
	{
		if (slot is < 1 or > 3) return false;

		if (!UseBackend)
		{
			DeleteLocalFile(slot);
			return true;
		}

		string pid = GetOrCreatePlayerId();
		string url = $"{GetBackendBaseUrl()}/api/players/{Uri.EscapeDataString(pid)}/slots/{slot}";
		try
		{
			using var req = new HttpRequestMessage(HttpMethod.Delete, url);
			string key = GetApiKey();
			if (!string.IsNullOrEmpty(key))
				req.Headers.Add("X-API-Key", key);

			var resp = await Http.SendAsync(req);
			string body = await resp.Content.ReadAsStringAsync();
			if (!resp.IsSuccessStatusCode && resp.StatusCode != HttpStatusCode.NotFound)
			{
				GD.PrintErr($"SaveApi delete HTTP {(int)resp.StatusCode} — {body}");
				return false;
			}
			DeleteLocalFile(slot);
			return true;
		}
		catch (Exception e)
		{
			GD.PrintErr($"SaveApi delete: {e.Message}");
			return false;
		}
	}
}
