using System;
using System.Globalization;
using System.Net;

namespace MayBi;

// Small, self-contained pages served from the temporary capability URL. No remote assets.
internal static class PhoneTransferPages
{
    private static bool IsRussian => Localization.Language == "ru";
    private static CultureInfo Culture => CultureInfo.GetCultureInfo(IsRussian ? "ru-RU" : "en-US");
    private static string T(string russian, string english) => IsRussian ? russian : english;
    // Text placed inside single-quoted JavaScript strings.
    private static string J(string russian, string english) => T(russian, english).Replace("\\", "\\\\").Replace("'", "\\'");

    internal static string Download(string name, long length, string route, DateTimeOffset expires) => Page(
        T("Скачать на телефон","Download to phone"), $$"""
        <h1>{{T("Скачать на телефон","Download to phone")}}</h1>
        <p class="intro">{{T("Файл готов к скачиванию.","The file is ready to download.")}}</p>
        <section class="file" aria-label="{{T("Выбранный файл","Selected file")}}">
          <span class="file-icon" aria-hidden="true">{{FileIcon}}</span>
          <div class="details">
            <strong class="filename">{{WebUtility.HtmlEncode(name)}}</strong>
            <span class="muted">{{Size(length)}}</span>
          </div>
        </section>
        <a class="primary" href="{{WebUtility.HtmlEncode(route)}}">{{T("Скачать файл","Download file")}}</a>
        <p class="hint">{{T("Ход скачивания и сохранённый файл — в загрузках браузера.","Download progress and the saved file are in your browser downloads.")}}</p>
        """, expires);

    internal static string Upload(DateTimeOffset expires, long maxFile, long maxSession, int maxCount) => Page(
        T("Отправить на компьютер","Send to computer"), $$"""
        <h1>{{T("Отправить на компьютер","Send to computer")}}</h1>
        <p class="intro">{{T("Выберите файл на телефоне.","Choose a file on your phone.")}}</p>
        <label class="file chooser" for="file">
          <input id="file" type="file" data-max-bytes="{{maxFile.ToString(CultureInfo.InvariantCulture)}}">
          <span class="file-icon" aria-hidden="true">{{FileIcon}}</span>
          <span class="details">
            <strong id="name" class="filename">{{T("Выбрать файл","Choose file")}}</strong>
            <span id="size" class="muted">{{T("До ","Up to ")}}{{Size(maxFile)}}{{T(" на файл"," per file")}}</span>
          </span>
          <svg class="chevron" aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="m9 18 6-6-6-6"/></svg>
        </label>
        <button class="primary" id="send" type="button" disabled>{{T("Отправить файл","Send file")}}</button>
        <div id="transfer" hidden>
          <progress id="progress" aria-label="{{T("Ход отправки","Upload progress")}}" max="100"></progress>
          <p id="amount" class="amount"></p>
        </div>
        <p id="status" class="status" role="status" aria-live="polite" hidden></p>
        <noscript><p class="status" data-kind="error">{{T("Для отправки файла включите JavaScript в браузере.","Turn on JavaScript in your browser to send a file.")}}</p></noscript>
        <p class="hint">{{T("За один сеанс — до "+maxCount+" файлов и "+Size(maxSession)+" суммарно.","Per session: up to "+maxCount+" files and "+Size(maxSession)+" in total.")}}</p>
        """, expires, UploadScript);

    private static string Page(string title, string content, DateTimeOffset expires, string script = "") => $$"""
        <!doctype html>
        <html lang="{{(IsRussian ? "ru" : "en")}}">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width,initial-scale=1">
          <meta name="theme-color" content="#101114">
          <title>{{title}} — MayBi</title>
          <style>{{Styles}}</style>
        </head>
        <body>
          <main>
            <header><span class="brand-mark" aria-hidden="true"></span>MayBi</header>
            {{content}}
            <footer>
              <p>{{T("Ссылка до ","Link valid until ")}}{{expires.ToLocalTime().ToString("HH:mm", Culture)}}{{T(" (время ПК)"," (PC time)")}}</p>
              <p>{{T("Только в доверенной локальной сети. HTTP без шифрования.","Trusted local network only. Plain HTTP, not encrypted.")}}</p>
            </footer>
          </main>
          {{script}}
        </body>
        </html>
        """;

    private static string Size(long bytes)
    {
        double value = bytes;
        string[] units = IsRussian ? ["Б", "КБ", "МБ", "ГБ", "ТБ"] : ["B", "KB", "MB", "GB", "TB"];
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return value.ToString(unit == 0 ? "0" : "0.#", Culture) + " " + units[unit];
    }

    private const string FileIcon = """
        <svg aria-hidden="true" width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M13 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-9Z"/><path d="M13 3v7h7M8 15h8M8 18h5"/></svg>
        """;

    private const string Styles = """
        :root{color-scheme:dark;--bg:#101114;--surface:#1b1e22;--line:#353a3e;--text:#f2f4f3;--muted:#b6bdba;--accent:#c9ecdf;--accent-text:#152b26;--error:#ffb4b4;font:16px/1.5 system-ui,sans-serif}
        *{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text)}
        main{width:min(100%,480px);margin:auto;padding:clamp(24px,7vw,40px);padding-top:max(32px,env(safe-area-inset-top));padding-bottom:max(28px,env(safe-area-inset-bottom))}
        header{display:flex;align-items:center;gap:9px;margin-bottom:34px;color:var(--accent);font-size:18px;font-weight:700;letter-spacing:-.02em}
        .brand-mark{display:block;width:15px;height:15px;border-radius:5px;background:var(--accent);transform:rotate(-12deg)}
        h1{font-size:clamp(24px,6.7vw,30px);letter-spacing:-.03em;line-height:1.18;margin:0 0 8px;font-weight:700;text-wrap:balance}
        p{margin:0}.intro{color:var(--muted);margin-bottom:24px}.muted,.hint,footer{color:var(--muted);font-size:14px}
        .file{display:flex;align-items:center;gap:12px;min-width:0;padding:16px;background:var(--surface);border:1px solid var(--line);border-radius:14px;margin-bottom:16px}
        .file-icon{display:grid;place-items:center;flex:none;width:44px;height:48px;color:var(--accent)}
        .details{display:flex;flex:1 1 0;flex-direction:column;gap:2px;min-width:0}.filename{font-weight:600;overflow-wrap:anywhere;line-height:1.35}.chevron{flex:none;color:var(--muted)}
        .chooser{cursor:pointer;position:relative}.chooser input{position:absolute;inset:0;width:100%;height:100%;opacity:0;cursor:pointer}.chooser:has(input:disabled){opacity:.72;cursor:default}.chooser input:disabled{cursor:default}
        .primary{display:flex;width:100%;min-height:54px;align-items:center;justify-content:center;text-align:center;padding:12px 16px;border:0;border-radius:12px;background:var(--accent);color:var(--accent-text);text-decoration:none;font:600 16px/1.4 system-ui,sans-serif;cursor:pointer}
        .primary:disabled{opacity:.52;cursor:not-allowed}.primary:active:not(:disabled){background:#acd7c6}
        .primary:focus-visible,.chooser:focus-within{outline:2px solid var(--accent);outline-offset:4px}
        @media(hover:hover){.primary:hover:not(:disabled){background:#d9f7eb}.chooser:hover:not(:has(input:disabled)){border-color:var(--accent)}}
        .hint{margin-top:13px}.status{margin-top:13px;overflow-wrap:anywhere}.status[data-kind=success]{color:var(--accent)}.status[data-kind=error]{color:var(--error)}
        #transfer{margin-top:17px}progress{display:block;width:100%;height:8px;accent-color:var(--accent);border-radius:8px}.amount{margin-top:6px;color:var(--muted);font-size:14px;font-variant-numeric:tabular-nums}
        footer{margin-top:30px;padding-top:17px;border-top:1px solid var(--line);display:grid;gap:4px;font-size:13px}::selection{background:var(--accent);color:var(--accent-text)}[hidden]{display:none!important}
        """;

    private static string UploadScript => $$"""
        <script>
        (()=>{
          const input=document.getElementById('file'),send=document.getElementById('send'),name=document.getElementById('name'),size=document.getElementById('size');
          const status=document.getElementById('status'),transfer=document.getElementById('transfer'),progress=document.getElementById('progress'),amount=document.getElementById('amount');
          const maxBytes=Number(input.dataset.maxBytes),units={{(IsRussian ? "['Б','КБ','МБ','ГБ','ТБ']" : "['B','KB','MB','GB','TB']")}};
          let busy=false;
          function format(bytes){let unit=0;while(bytes>=1024&&unit<units.length-1){bytes/=1024;unit++}return bytes.toLocaleString('{{(IsRussian ? "ru-RU" : "en-US")}}',{maximumFractionDigits:unit===0?0:1})+' '+units[unit]}
          function message(text,kind=''){status.textContent=text;status.dataset.kind=kind;status.hidden=!text}
          function selection(){
            const file=input.files[0];name.textContent=file?file.name:'{{J("Выбрать файл","Choose file")}}';size.textContent=file?format(file.size):'{{J("До ","Up to ")}}'+format(maxBytes)+'{{J(" на файл"," per file")}}';
            send.disabled=busy||!file||file.size>maxBytes;
          }
          input.addEventListener('change',()=>{
            selection();transfer.hidden=true;
            const file=input.files[0];message(file&&file.size>maxBytes?'{{J("Файл слишком большой. Максимум ","The file is too large. Maximum is ")}}'+format(maxBytes)+'.':'','error');
          });
          send.addEventListener('click',()=>{
            const file=input.files[0];if(busy||!file||file.size>maxBytes)return;
            busy=true;input.disabled=true;selection();send.textContent='{{J("Отправляется…","Sending…")}}';
            transfer.hidden=false;progress.removeAttribute('value');amount.textContent='';message('{{J("Передача файла…","Sending file…")}}');
            const xhr=new XMLHttpRequest();let finished=false;
            function finish(text,ok){
              if(finished)return;finished=true;busy=false;input.disabled=false;transfer.hidden=true;
              if(ok)input.value='';selection();send.textContent='{{J("Отправить файл","Send file")}}';message(text,ok?'success':'error');
            }
            function connectionError(){finish('{{J("Не удалось подтвердить отправку. Проверьте файл на ПК и при необходимости повторите.","Could not confirm the upload. Check the file on the PC and try again if needed.")}}',false)}
            xhr.upload.onprogress=e=>{
              if(finished||!e.lengthComputable||e.total<=0)return;
              const percent=Math.min(100,Math.floor(e.loaded*100/e.total));progress.value=percent;
              amount.textContent=format(e.loaded)+' / '+format(e.total)+' · '+percent+'%';
            };
            xhr.upload.onload=()=>{if(finished)return;progress.removeAttribute('value');amount.textContent='';message('{{J("Данные отправлены. Ожидаем сохранения на ПК…","Data sent. Waiting for the PC to save it…")}}')};
            xhr.onload=()=>{
              if(xhr.status===201){
                const prefix='Файл принят / File received: ',saved=xhr.responseText.startsWith(prefix)?xhr.responseText.slice(prefix.length):file.name;
                finish('{{J("Сохранено на ПК: ","Saved on the PC: ")}}'+saved,true);
              }else if(xhr.status===413){finish('{{J("Достигнут лимит файла или сеанса. Выберите меньший файл либо откройте на ПК новый сеанс.","The file or session limit was reached. Choose a smaller file or start a new session on the PC.")}}',false)}
              else if(xhr.status===404||xhr.status===410){finish('{{J("Ссылка недействительна. Откройте на ПК новый сеанс.","This link is no longer valid. Start a new session on the PC.")}}',false)}
              else if(xhr.status===400){finish('{{J("Не удалось принять файл. Выберите его заново.","The file could not be accepted. Choose it again.")}}',false)}
              else{connectionError()}
            };
            xhr.onerror=connectionError;xhr.onabort=connectionError;xhr.ontimeout=connectionError;
            try{xhr.open('POST',location.pathname);xhr.setRequestHeader('Content-Type','application/octet-stream');xhr.setRequestHeader('X-File-Name',encodeURIComponent(file.name));xhr.send(file)}catch(e){connectionError()}
          });
          selection();
        })();
        </script>
        """;
}
