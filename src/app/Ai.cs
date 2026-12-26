// 日省 · 云端 AI（OpenAI 兼容接口，原生 HTTP 调用，不经过浏览器）
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

static class AiClient
{
    public static bool Ready()
    {
        AiConfig ai = App.Config.ai;
        return ai.on && !string.IsNullOrEmpty(ai.apiKey) && !string.IsNullOrEmpty(ai.baseUrl);
    }

    public static Dictionary<string, string> Msg(string role, string content)
    {
        Dictionary<string, string> m = new Dictionary<string, string>();
        m["role"] = role;
        m["content"] = content;
        return m;
    }

    /// <summary>调用 /chat/completions。onDelta 不为 null 时使用 SSE 流式输出。</summary>
    public static string Chat(List<Dictionary<string, string>> messages, bool json, double temperature, Action<string, string> onDelta)
    {
        if (!Ready()) throw new Exception("NO_KEY");
        AiConfig cfg = App.Config.ai;
        string baseUrl = cfg.baseUrl.TrimEnd('/');
        string url = baseUrl + "/chat/completions";

        Dictionary<string, object> body = new Dictionary<string, object>();
        body["model"] = cfg.model;
        body["messages"] = messages;
        body["temperature"] = temperature;
        body["stream"] = onDelta != null;
        if (json)
        {
            Dictionary<string, object> rf = new Dictionary<string, object>();
            rf["type"] = "json_object";
            body["response_format"] = rf;
        }
        byte[] payload = Encoding.UTF8.GetBytes(Json.Stringify(body));

        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = "POST";
        req.ContentType = "application/json";
        req.Accept = onDelta != null ? "text/event-stream" : "application/json";
        req.Headers["Authorization"] = "Bearer " + cfg.apiKey;
        req.Timeout = 60000;
        req.ReadWriteTimeout = 180000;
        req.AllowReadStreamBuffering = false;
        req.ContentLength = payload.Length;
        req.UserAgent = "Rixing/" + App.Version;
        try
        {
            using (Stream rs = req.GetRequestStream()) rs.Write(payload, 0, payload.Length);
        }
        catch (WebException ex)
        {
            throw new Exception(DescribeError(ex));
        }

        WebResponse resp;
        try { resp = req.GetResponse(); }
        catch (WebException ex) { throw new Exception(DescribeError(ex)); }

        using (resp)
        using (Stream stream = resp.GetResponseStream())
        using (StreamReader sr = new StreamReader(stream, Encoding.UTF8, true))
        {
            if (onDelta == null)
            {
                string text = sr.ReadToEnd();
                Dictionary<string, object> root = Json.Obj(Json.Parse(text));
                if (root == null) throw new Exception("返回格式无法解析");
                return ExtractMessage(root, text);
            }
            string full = "";
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                string s = line.Trim();
                if (s.Length == 0 || !s.StartsWith("data:", StringComparison.Ordinal)) continue;
                string data = s.Substring(5).Trim();
                if (data == "[DONE]") break;
                try
                {
                    Dictionary<string, object> j = Json.Obj(Json.Parse(data));
                    if (j == null) continue;
                    string delta = ExtractDelta(j);
                    if (!string.IsNullOrEmpty(delta))
                    {
                        full += delta;
                        onDelta(delta, full);
                    }
                }
                catch { }
            }
            return full;
        }
    }

    static string ExtractMessage(Dictionary<string, object> root, string raw)
    {
        IList choices = Json.List(Json.Get(root, "choices"));
        if (choices == null || choices.Count == 0) throw new Exception("返回内容为空：" + App.Slice(raw ?? "", 120));
        Dictionary<string, object> c0 = Json.Obj(choices[0]);
        Dictionary<string, object> msg = Json.Obj(Json.Get(c0, "message"));
        string content = msg != null ? (Json.Str(Json.Get(msg, "content")) ?? "") : "";
        return content;
    }

    static string ExtractDelta(Dictionary<string, object> j)
    {
        IList choices = Json.List(Json.Get(j, "choices"));
        if (choices == null || choices.Count == 0) return null;
        Dictionary<string, object> c0 = Json.Obj(choices[0]);
        Dictionary<string, object> delta = Json.Obj(Json.Get(c0, "delta"));
        if (delta == null) return null;
        return Json.Str(Json.Get(delta, "content"));
    }

    static string DescribeError(WebException ex)
    {
        try
        {
            if (ex.Response != null)
            {
                HttpWebResponse r = ex.Response as HttpWebResponse;
                int code = r != null ? (int)r.StatusCode : 0;
                using (Stream s = ex.Response.GetResponseStream())
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                {
                    string body = sr.ReadToEnd();
                    return "HTTP " + code + " " + App.Slice(body, 180);
                }
            }
        }
        catch { }
        return ex.Message;
    }
}
