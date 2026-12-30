//! 只读 GitHub Releases API 的版本检查（只提醒，不自动下载或安装）。
//!
//! 这里的测试先于实现编写，固定住版本比较、仓库地址校验、响应解析和只读 HTTP 行为。

use std::time::Duration;

/// 自动检查间隔（启动时立即检查一次，之后每 24 小时一次）。
pub const CHECK_INTERVAL_SECS: u64 = 24 * 60 * 60;
/// 一次 GitHub API 请求的总超时时间。
pub const REQUEST_TIMEOUT_SECS: u64 = 10;

/// 一次只读版本检查的结果。
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum CheckResult {
    UpToDate { latest: String },
    Available { latest: String, url: String },
}

/// 设置页和全局提醒横条展示的更新状态。
#[derive(Clone, Debug, PartialEq, Eq)]
pub enum UpdateNotice {
    Idle,
    NotConfigured,
    Checking,
    UpToDate { latest: String },
    Available { latest: String, url: String },
    Failed(String),
}

impl Default for UpdateNotice {
    fn default() -> Self {
        Self::Idle
    }
}

impl UpdateNotice {
    pub fn message(&self, current: &str) -> String {
        match self {
            Self::Idle => "尚未检查更新（仅提醒，不自动下载）".into(),
            Self::NotConfigured => "未设置更新仓库（owner/repo）；留空不会发起网络请求".into(),
            Self::Checking => "正在检查 GitHub Releases…".into(),
            Self::UpToDate { latest } => format!("当前 v{current} 已是最新或领先于发布页 v{latest}"),
            Self::Available { latest, .. } => format!(
                "发现新版本 v{latest}（当前 v{current}）；仅提醒，不会自动下载或安装，需自行打开发布页下载。"
            ),
            Self::Failed(e) => format!("检查失败：{e}"),
        }
    }
}

/// 只接受 `owner/repo` 或 GitHub 仓库链接，返回规范化的 `owner/repo`。
pub fn normalize_repo(raw: &str) -> Result<String, String> {
    let mut s = raw.trim().trim_end_matches('/').to_string();
    let lower = s.to_ascii_lowercase();
    for prefix in [
        "https://github.com/",
        "http://github.com/",
        "https://www.github.com/",
        "github.com/",
    ] {
        if lower.starts_with(prefix) {
            s = s[prefix.len()..].to_string();
            break;
        }
    }
    if let Some(stripped) = s.strip_suffix(".git") {
        s = stripped.to_string();
    }
    s = s.trim_end_matches('/').to_string();
    let parts: Vec<&str> = s.split('/').collect();
    let valid = |part: &str| {
        !part.is_empty()
            && part != "."
            && part != ".."
            && part
                .chars()
                .all(|c| c.is_ascii_alphanumeric() || matches!(c, '.' | '_' | '-'))
    };
    if parts.len() != 2 || !valid(parts[0]) || !valid(parts[1]) {
        return Err("更新仓库格式应为 owner/repo（例如 yourname/leigod-pause-plus），也可粘贴 GitHub 仓库链接".into());
    }
    Ok(s)
}

/// 只构造只读的 Releases API URL。
pub fn releases_api_url(repo: &str) -> Result<String, String> {
    let repo = normalize_repo(repo)?;
    Ok(format!("https://api.github.com/repos/{repo}/releases/latest"))
}

fn version_key(raw: &str) -> Option<(u64, u64, u64)> {
    let s = raw.trim();
    let s = s.strip_prefix('v').or_else(|| s.strip_prefix('V')).unwrap_or(s);
    let core = s.split(['-', '+']).next()?;
    let mut parts = core.split('.');
    let major = parts.next()?.parse().ok()?;
    let minor = parts.next()?.parse().ok()?;
    let patch = parts.next()?.parse().ok()?;
    if parts.next().is_some() {
        return None;
    }
    Some((major, minor, patch))
}

/// 按数字逐段比较（3.5.10 大于 3.5.2）。版本号无法识别时不算有更新。
pub fn is_newer(latest: &str, current: &str) -> bool {
    match (version_key(latest), version_key(current)) {
        (Some(l), Some(c)) => l > c,
        _ => false,
    }
}

/// 解析 `/releases/latest` 的 JSON。只有正式、已发布且版本更大的 Release 才提示。
pub fn parse_latest_release(body: &str, current: &str) -> Result<CheckResult, String> {
    let value: serde_json::Value =
        serde_json::from_str(body).map_err(|e| format!("GitHub 返回的版本信息无法解析：{e}"))?;
    if value.get("draft").and_then(serde_json::Value::as_bool) == Some(true) {
        return Err("GitHub 返回的是草稿发布，已忽略".into());
    }
    if value.get("prerelease").and_then(serde_json::Value::as_bool) == Some(true) {
        return Err("GitHub 返回的是预发布版本，已忽略".into());
    }
    let tag = value
        .get("tag_name")
        .and_then(serde_json::Value::as_str)
        .ok_or_else(|| "GitHub 版本信息缺少 tag_name".to_string())?;
    let latest = tag
        .trim()
        .trim_start_matches(|c| c == 'v' || c == 'V')
        .to_string();
    version_key(&latest).ok_or_else(|| format!("无法识别发布版本号：{tag}"))?;
    version_key(current)
        .ok_or_else(|| format!("无法识别当前程序版本号：{current}"))?;
    if is_newer(&latest, current) {
        let url = value
            .get("html_url")
            .and_then(serde_json::Value::as_str)
            .filter(|u| u.starts_with("https://github.com/"))
            .ok_or_else(|| "GitHub 版本信息缺少有效的发布页地址".to_string())?;
        Ok(CheckResult::Available {
            latest,
            url: url.to_string(),
        })
    } else {
        Ok(CheckResult::UpToDate { latest })
    }
}

/// GET 一个 Releases JSON 地址并比较版本。这里只读文本，不下载任何发布附件。
pub fn check_latest_url(
    api_url: &str,
    current: &str,
    timeout: Duration,
) -> Result<CheckResult, String> {
    let client = reqwest::blocking::Client::builder()
        .timeout(timeout)
        .connect_timeout(timeout)
        .build()
        .map_err(|e| format!("无法创建更新检查请求：{e}"))?;
    let response = client
        .get(api_url)
        .header(reqwest::header::ACCEPT, "application/vnd.github+json")
        .header(
            reqwest::header::USER_AGENT,
            concat!("leigod-pause/", env!("CARGO_PKG_VERSION")),
        )
        .send()
        .map_err(|e| {
            if e.is_timeout() {
                "请求超时，请稍后重试".to_string()
            } else {
                format!("请求 GitHub 失败：{e}")
            }
        })?;
    let status = response.status();
    if status.as_u16() == 404 {
        return Err("该仓库没有可用的正式 Release（HTTP 404）；请确认仓库地址，并先在 GitHub 发布 Release".into());
    }
    if status.as_u16() == 403 || status.as_u16() == 429 {
        return Err(format!("GitHub API 限流或拒绝访问（HTTP {}），请稍后再试", status.as_u16()));
    }
    if !status.is_success() {
        return Err(format!("GitHub 返回 HTTP {}", status.as_u16()));
    }
    let body = response
        .text()
        .map_err(|e| format!("读取 GitHub 版本信息失败：{e}"))?;
    parse_latest_release(&body, current)
}

pub fn check_latest(repo: &str, current: &str, timeout: Duration) -> Result<CheckResult, String> {
    let url = releases_api_url(repo)?;
    check_latest_url(&url, current, timeout)
}
#[cfg(test)]
mod tests {
    use super::*;
    use std::io::{Read, Write};
    use std::net::TcpListener;
    use std::thread;
    use std::time::Duration;

    const RELEASE: &str = r#"{"tag_name":"v3.5.3","html_url":"https://github.com/example/leigod-pause-plus/releases/tag/v3.5.3","draft":false,"prerelease":false}"#;

    fn serve_once(status: &str, body: &str) -> (String, thread::JoinHandle<()>) {
        let listener = TcpListener::bind("127.0.0.1:0").expect("bind loopback");
        let port = listener.local_addr().expect("local addr").port();
        let status = status.to_string();
        let body = body.to_string();
        let handle = thread::spawn(move || {
            let (mut stream, _) = listener.accept().expect("accept one request");
            let mut buf = [0u8; 4096];
            let _ = stream.read(&mut buf);
            let response = format!(
                "HTTP/1.1 {status}\r\nContent-Type: application/json\r\nContent-Length: {}\r\nConnection: close\r\n\r\n{body}",
                body.as_bytes().len()
            );
            stream.write_all(response.as_bytes()).expect("write response");
        });
        (format!("http://127.0.0.1:{port}/releases/latest"), handle)
    }

    #[test]
    fn version_comparison_is_numeric_not_lexical() {
        assert!(is_newer("3.5.10", "3.5.2"));
        assert!(is_newer("v3.6.0", "3.5.2"));
        assert!(!is_newer("3.5.2", "3.5.2"));
        assert!(!is_newer("3.5.0", "3.5.2"));
        assert!(!is_newer("not-a-version", "3.5.2"));
    }

    #[test]
    fn parses_v_prefixed_latest_release_as_available() {
        assert_eq!(
            parse_latest_release(RELEASE, "3.5.2").unwrap(),
            CheckResult::Available {
                latest: "3.5.3".into(),
                url: "https://github.com/example/leigod-pause-plus/releases/tag/v3.5.3".into(),
            }
        );
    }

    #[test]
    fn does_not_report_equal_or_older_release_as_an_update() {
        let same = RELEASE.replace("v3.5.3", "v3.5.2");
        assert!(matches!(parse_latest_release(&same, "3.5.2").unwrap(), CheckResult::UpToDate { .. }));
        let old = RELEASE.replace("v3.5.3", "v3.5.0");
        assert!(matches!(parse_latest_release(&old, "3.5.2").unwrap(), CheckResult::UpToDate { .. }));
    }

    #[test]
    fn rejects_draft_prerelease_and_malformed_release() {
        assert!(parse_latest_release(&RELEASE.replace("false}", "true}"), "3.5.2").is_err());
        assert!(parse_latest_release("{}", "3.5.2").is_err());
        assert!(parse_latest_release(&RELEASE.replace("v3.5.3\"", "nightly\""), "3.5.2").is_err());
    }

    #[test]
    fn accepts_owner_repo_or_github_url_and_builds_read_only_api_url() {
        assert_eq!(normalize_repo("  Example/leigod-pause-plus  ").unwrap(), "Example/leigod-pause-plus");
        assert_eq!(normalize_repo("https://github.com/Example/leigod-pause-plus/").unwrap(), "Example/leigod-pause-plus");
        assert_eq!(normalize_repo("Example/leigod-pause-plus.git").unwrap(), "Example/leigod-pause-plus");
        assert_eq!(releases_api_url("Example/leigod-pause-plus").unwrap(), "https://api.github.com/repos/Example/leigod-pause-plus/releases/latest");
        for bad in ["", "onlyowner", "https://gitlab.com/a/b", "a/b/c", "a/..", "a/b c"] {
            assert!(normalize_repo(bad).is_err(), "should reject {bad:?}");
        }
    }

    #[test]
    fn checks_latest_release_over_http_without_downloading_anything() {
        let (url, server) = serve_once("200 OK", RELEASE);
        let result = check_latest_url(&url, "3.5.2", Duration::from_secs(3)).unwrap();
        server.join().unwrap();
        assert_eq!(result, CheckResult::Available {
            latest: "3.5.3".into(),
            url: "https://github.com/example/leigod-pause-plus/releases/tag/v3.5.3".into(),
        });
    }

    #[test]
    fn http_404_is_reported_as_a_release_lookup_problem() {
        let (url, server) = serve_once("404 Not Found", "{}");
        let err = check_latest_url(&url, "3.5.2", Duration::from_secs(3)).unwrap_err();
        server.join().unwrap();
        assert!(err.contains("404"), "unexpected error: {err}");
    }

    #[test]
    fn notice_text_mentions_current_and_latest_version_and_never_offers_auto_install() {
        let notice = UpdateNotice::Available { latest: "3.5.3".into(), url: "https://github.com/example/x/releases/tag/v3.5.3".into() };
        let text = notice.message("3.5.2");
        assert!(text.contains("3.5.2") && text.contains("3.5.3"));
        assert!(text.contains("不会自动下载"));
    }
}
