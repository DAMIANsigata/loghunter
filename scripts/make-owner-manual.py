# -*- coding: utf-8 -*-
"""Generates the owner's manual (Romanian) for LogHunter on the Desktop."""
import os, sys
from docx import Document
from docx.shared import Pt, RGBColor, Cm
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.oxml.ns import qn
from docx.oxml import OxmlElement

OUT = os.path.join(os.path.expanduser("~"), "OneDrive", "Desktop", "LogHunter-Manual-Proprietar.docx")
if len(sys.argv) > 1:
    OUT = sys.argv[1]

doc = Document()

# ---------- base styles ----------
st = doc.styles["Normal"]
st.font.name = "Calibri"
st.font.size = Pt(10.5)

for sec in doc.sections:
    sec.top_margin = Cm(2.0); sec.bottom_margin = Cm(2.0)
    sec.left_margin = Cm(2.0); sec.right_margin = Cm(2.0)

ACCENT = RGBColor(0x0B, 0x3D, 0x6B)
MUTED = RGBColor(0x55, 0x60, 0x70)

def h(text, level=1):
    p = doc.add_heading(text, level=level)
    for r in p.runs:
        r.font.color.rgb = ACCENT
    return p

def p(text="", bold=False, italic=False, size=None, color=None):
    para = doc.add_paragraph()
    run = para.add_run(text)
    run.bold = bold; run.italic = italic
    if size: run.font.size = Pt(size)
    if color: run.font.color.rgb = color
    return para

def bullet(text, bold_prefix=None):
    para = doc.add_paragraph(style="List Bullet")
    if bold_prefix:
        r = para.add_run(bold_prefix); r.bold = True
    para.add_run(text)
    return para

def numbered(text, bold_prefix=None):
    para = doc.add_paragraph(style="List Number")
    if bold_prefix:
        r = para.add_run(bold_prefix); r.bold = True
    para.add_run(text)
    return para

def shade(para, fill="EEF2F7"):
    pPr = para._p.get_or_add_pPr()
    shd = OxmlElement("w:shd"); shd.set(qn("w:val"), "clear"); shd.set(qn("w:color"), "auto"); shd.set(qn("w:fill"), fill)
    pPr.append(shd)

def code(text):
    para = doc.add_paragraph()
    run = para.add_run(text)
    run.font.name = "Consolas"; run.font.size = Pt(8.5)
    r = run._element.rPr.rFonts
    r.set(qn("w:eastAsia"), "Consolas")
    shade(para)
    return para

def table(headers, rows, widths=None, font_size=9):
    t = doc.add_table(rows=1, cols=len(headers))
    t.style = "Light Grid Accent 1"
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    hdr = t.rows[0].cells
    for i, htxt in enumerate(headers):
        hdr[i].text = ""
        run = hdr[i].paragraphs[0].add_run(htxt); run.bold = True; run.font.size = Pt(font_size)
    for row in rows:
        cells = t.add_row().cells
        for i, val in enumerate(row):
            cells[i].text = ""
            run = cells[i].paragraphs[0].add_run(str(val)); run.font.size = Pt(font_size)
            if i == 0: run.bold = True
    if widths:
        for i, w in enumerate(widths):
            for row in t.rows:
                row.cells[i].width = Cm(w)
    doc.add_paragraph()
    return t

# ---------- cover ----------
t = doc.add_paragraph(); t.alignment = WD_ALIGN_PARAGRAPH.CENTER
r = t.add_run("LogHunter"); r.font.size = Pt(34); r.bold = True; r.font.color.rgb = ACCENT
t2 = doc.add_paragraph(); t2.alignment = WD_ALIGN_PARAGRAPH.CENTER
r = t2.add_run("Manualul proprietarului"); r.font.size = Pt(20); r.font.color.rgb = ACCENT
t3 = doc.add_paragraph(); t3.alignment = WD_ALIGN_PARAGRAPH.CENTER
r = t3.add_run("Ce face aplicația · cum este construită · unde este publicată · cum o administrezi singur")
r.italic = True; r.font.size = Pt(11); r.font.color.rgb = MUTED

doc.add_paragraph()
t4 = doc.add_paragraph(); t4.alignment = WD_ALIGN_PARAGRAPH.CENTER
r = t4.add_run("DOCUMENT INTERN — pentru Damian Gherman · nu se publică")
r.bold = True; r.font.size = Pt(10.5); r.font.color.rgb = RGBColor(0xA0, 0x30, 0x20)
t5 = doc.add_paragraph(); t5.alignment = WD_ALIGN_PARAGRAPH.CENTER
r = t5.add_run("Actualizat: 22 decembrie 2026 · versiunea aplicației: 1.0.1")
r.font.size = Pt(10); r.font.color.rgb = MUTED

doc.add_paragraph()
p("Cuprins", bold=True, size=13, color=ACCENT)
for line in [
    "1. Pe scurt: ce este LogHunter",
    "2. Ediții, funcții și prețuri",
    "3. Cu ce este construită (limbaje și tehnologii)",
    "4. Unde este publicată și conturile folosite",
    "5. Cum funcționează licențierea și la ce răspunde serverul",
    "6. Date, secrete și unde stau ele",
    "7. Cum îți generezi singur o cheie de licență",
    "8. Cum administrezi licențele (listă, revocare, extindere, dispozitive)",
    "9. Cum schimbi prețurile și link-urile de checkout",
    "10. Cum publici o versiune nouă a aplicației",
    "11. Cum actualizezi site-ul, serverul și variabilele Render",
    "12. Rotirea secretelor și a cheii de semnare",
    "13. Ce faci dacă… (probleme frecvente)",
    "14. Bani: payout, comisioane, taxe",
    "15. Harta fișierelor proiectului",
    "16. Fișă de referință rapidă (comenzi)",
]:
    p(line)

doc.add_page_break()

# ---------- 1 ----------
h("1. Pe scurt: ce este LogHunter")
p("LogHunter este o aplicație desktop pentru Windows 10/11 (x64) care citește jurnalele de evenimente Windows de pe calculatorul utilizatorului și le transformă într-o listă scurtă de constatări: fiecare cu severitate, explicație în limbaj simplu, evenimentele care au declanșat-o și un pas următor sugerat. Totul se întâmplă local — fără cloud, fără cont, fără telemetrie.")
p("Există două ediții în același executabil:")
bullet("Event Explorer, tablou de bord simplu, 21 de reguli standard de detecție, export CSV; nu necesită cheie și funcționează fără internet.", "Ediția Free — ")
bullet("19 reguli avansate, 10 reguli de corelare, monitorizare continuă cu notificări, investigații, rapoarte PDF, reguli personalizate; se activează cu o cheie de licență.", "Ediția Pro — ")
p("LogHunter nu este antivirus, EDR sau SIEM. Constatările sunt indicatori euristici: pot fi fals-pozitive, iar acoperirea depinde de canalele analizate și de setările de audit Windows. Aplicația spune unde să te uiți; decizia rămâne a utilizatorului.", italic=True)

# ---------- 2 ----------
h("2. Ediții, funcții și prețuri")
table(["Plan", "Preț", "Unde se cumpără", "Note"], [
    ["Free", "€0", "Microsoft Store / GitHub / site", "Fără cheie, fără cont, fără internet"],
    ["Pro Lifetime", "€29.99", "Gumroad — zozowave.gumroad.com/l/mhspry", "O singură plată, 2 dispozitive, 1 an de actualizări de reguli incluse"],
    ["Pro Monthly", "€5.99 / lună", "Paddle (pagina checkout.html?plan=monthly)", "Se reînnoiește automat; 2 dispozitive"],
    ["Pro Annual", "€49.99 / an", "Paddle (pagina checkout.html?plan=annual)", "Se reînnoiește automat; 2 dispozitive"],
], widths=[3.0, 2.3, 5.6, 6.0])
p("Numere de referință: 40 de reguli de detecție (21 Free + 19 Pro), 10 reguli de corelare (Pro), 2 dispozitive per licență, grație offline 30 de zile (lifetime) / 14 zile (abonament).")

# ---------- 3 ----------
h("3. Cu ce este construită (limbaje și tehnologii)")
table(["Componentă", "Limbaj / tehnologie", "Detalii"], [
    ["Aplicația desktop", "C# 12 / .NET 8 / WPF", "x64, executabil unic self-contained; pachete: Microsoft.Data.Sqlite, System.Diagnostics.EventLog, System.Security.Cryptography.ProtectedData"],
    ["Stocare locală", "SQLite", "loghunter.db în %LOCALAPPDATA%\\LogHunter (migrații cu PRAGMA user_version)"],
    ["Serverul de licențe", "JavaScript (Node.js ≥ 22.5, ESM)", "Fără dependențe npm: node:http, node:sqlite, node:crypto (ECDSA P-256), fetch"],
    ["Site-ul", "HTML + CSS + JavaScript", "Paginile din docs/ (index, privacy, terms, refund, checkout cu Paddle.js)"],
    ["Instalatorul", "Inno Setup (.iss) + PowerShell", "scripts/release.ps1, installer/LogHunter.iss"],
    ["Pachetul Microsoft Store", "MSIX (XML manifest)", "scripts/build-store-msix.ps1 (identitate ZWXDE.LogHunter)"],
    ["Teste automate", "xUnit (41 teste) + node:test (21 teste)", "tests/LogHunter.Core.Tests, server/test"],
    ["Unelte interne", "Python (Pillow), Node.js, PowerShell", "generare imagini/screenshots, CDP pentru browser, release"],
], widths=[3.3, 4.4, 9.2])

# ---------- 4 ----------
h("4. Unde este publicată și conturile folosite")
table(["Canal", "Link / ID", "Cont"], [
    ["GitHub (cod, releases, issues)", "github.com/DAMIANsigata/loghunter", "DAMIANsigata (damiangherman77@gmail.com)"],
    ["GitHub Releases", "github.com/DAMIANsigata/loghunter/releases/tag/v1.0.1", "aceleași"],
    ["Site (GitHub Pages)", "damiansigata.github.io/loghunter/  și  damiansigata.github.io", "repo damiansigata.github.io"],
    ["Server licențe (Render, plan Free)", "loghunter-api.onrender.com", "Render — login cu Google zozozwxde@gmail.com"],
    ["Gumroad (Pro Lifetime)", "zozowave.gumroad.com/l/mhspry · product ID 571325", "Zozo / zozozwxde@gmail.com"],
    ["Paddle (abonamente + checkout)", "vendors.paddle.com · produs pro_01mad559jwesnk491vdn5ywx68", "ZWXDE"],
    ["Microsoft Store / Partner Center", "apps.microsoft.com/detail/9pbtjhxx9pgp · product ID 9PBTJHXX9PGP", "DG / zozozwxde@outlook.com"],
    ["SourceForge", "sourceforge.net/projects/loghunter/", "zozozwxde"],
    ["AlternativeTo", "alternativeto.net/software/loghunter/", "zozozwxde"],
    ["Product Hunt", "producthunt.com/products/loghunter", "zozozwxde"],
    ["Repo privat de stare (backup DB)", "github.com/DAMIANsigata/loghunter-state (privat)", "DAMIANsigata"],
], widths=[4.2, 7.0, 5.6])
p("Starea publicării la data acestui manual: Microsoft Store — 1.0.0 publicat, update 1.0.1 în certificare; Paddle — cont activ, payout trimis spre verificare; AlternativeTo — în coada de review; MajorGeeks — e-mail trimis; Softpedia — de trimis manual (Cloudflare blochează Opera). Detalii curente: docs/PUBLICATION-STATUS.md.", size=9.5, italic=True)

# ---------- 5 ----------
h("5. Cum funcționează licențierea și la ce răspunde serverul")
p("Fluxul: aplicația trimite cheia + ID-ul dispozitivului (hash al MachineGuid) la server → serverul verifică cheia (hash SHA-256), limita de dispozitive și statusul, apoi emite un token semnat ECDSA P-256. Aplicația verifică tokenul offline cu cheia publică încorporată. Fără internet, aplicația folosește tokenul valabil până la expirarea grației; dacă serverul nu răspunde, aplicația rămâne în ediția Free și datele rămân intacte.")
p("Cheia privată de semnare stă DOAR pe server (local: server/keys/license-private-key.pem; live: variabila PRIVATE_KEY_PEM din Render). Cheia publică este încorporată în aplicație: src/LogHunter.Core/Resources/license-public-key.pem.")
table(["Endpoint", "Metodă", "Ce face"], [
    ["/v1/health", "GET", "Stare server: { ok: true, service, version, time }"],
    ["/v1/pricing", "GET", "Lista de prețuri și link-urile de checkout (din server/pricing.json)"],
    ["/v1/releases/latest", "GET", "Ultima versiune publicată (din server/releases.json) — folosit la verificarea actualizărilor"],
    ["/v1/activate", "POST", "{ key, deviceId, deviceName, appVersion, os } → token semnat"],
    ["/v1/validate", "POST", "Reînnoiește tokenul pentru o activare existentă"],
    ["/v1/deactivate", "POST", "Eliberează un dispozitiv (mută licența pe alt PC)"],
    ["/v1/checkout", "POST", "Creează o tranzacție Paddle și întoarce URL-ul de checkout"],
    ["/webhooks/paddle", "POST", "Evenimente Paddle (semnătură Paddle-Signature): transaction.completed → emite/prelungește licența; subscription.* ; adjustment.created → revocare la refund"],
    ["/webhooks/gumroad", "POST", "Ping Gumroad (X-Gumroad-Signature): sale → licență lifetime pe baza license_key-ului Gumroad; refunded/disputed → revocare"],
    ["/admin/stats", "GET", "Statistici (necesită Authorization: Bearer <ADMIN_TOKEN>)"],
    ["/admin/licenses", "GET / POST", "Listează licențele; creează licențe (plan, email, count, expiresInDays, maxDevices, note)"],
    ["/admin/licenses/<id>/revoke|reinstate|extend|deactivate-all", "POST", "Revocă, reactivează, prelungește (+days) sau șterge toate activările"],
], widths=[4.6, 1.9, 10.4])

# ---------- 6 ----------
h("6. Date, secrete și unde stau ele")
table(["Ce", "Unde", "Observații"], [
    ["Cheia privată ECDSA (semnare licențe)", "server/keys/license-private-key.pem (local) · Render env PRIVATE_KEY_PEM", "Secret. Nu se urcă în Git. Prin urmare, nu o trimite nimănui."],
    ["Token admin (producție)", "Render → loghunter-api → Environment → ADMIN_TOKEN", "Valoare: 7ed2cdf39f9a440d095d7d68c0fe3c490aa1d52ec07841ea"],
    ["Token admin (local)", "server/.env → ADMIN_TOKEN", "dev-admin (doar pentru serverul local)"],
    ["Chei API Paddle + prețuri", "server/.env (local) și Render env: PADDLE_API_KEY, PADDLE_WEBHOOK_SECRET, PADDLE_PRICE_LIFETIME/MONTHLY/ANNUAL", "Produție; nu le publica"],
    ["Semnătură Gumroad", "server/.env și Render env: GUMROAD_SIGNING_SECRET, GUMROAD_PRODUCT_LIFETIME=571325", "Ping-ul Gumroad e semnat"],
    ["Backup DB (GitHub)", "Render env: GITHUB_BACKUP_REPO=DAMIANsigata/loghunter-state, GITHUB_BACKUP_TOKEN (token clasic cu scope repo)", "Baza SQLite se urcă aici la ~10 s după modificări și se restaurează la pornire"],
    ["Baza de licențe (live)", "/app/data/licenses.db în containerul Render (efemer) + copia din loghunter-state/licenses.db", "Nu o edita manual; folosește admin API"],
    ["Datele aplicației pe PC", "%LOCALAPPDATA%\\LogHunter — loghunter.db, license.dat, pricing-cache.json, config.json, exports, reports, logs", "config.json poate suprascrie apiBaseUrl etc."],
    ["Fișe locale cu secrete", "server/.env, _testdata/ (tokeni, admin-token.txt), _tools/", "_testdata și _tools sunt ignorate de Git"],
], widths=[4.4, 7.4, 5.2], font_size=8.5)
p("Toate secretele sunt deja în server/.env (local) și în Render env. Dacă schimbi un secret, schimbă-l în ambele locuri (sau doar în Render dacă nu folosești serverul local).", italic=True, size=9.5)

# ---------- 7 ----------
h("7. Cum îți generezi singur o cheie de licență")
p("Varianta recomandată — prin API-ul serverului live (cheia ajunge direct în baza pe care o folosesc aplicațiile clienților). Deschide PowerShell și rulează:", bold=True)
code("""$token = "7ed2cdf39f9a440d095d7d68c0fe3c490aa1d52ec07841ea"
$body  = @{ plan = "lifetime"; email = "client@exemplu.md"; note = "vanzare manuala"; count = 1 } | ConvertTo-Json
$r = Invoke-RestMethod -Method Post -Uri "https://loghunter-api.onrender.com/admin/licenses" -Headers @{ Authorization = "Bearer $token" } -ContentType "application/json" -Body $body
$r.created | Format-List key, @{n='licenseId';e={$_.license.id}}, @{n='plan';e={$_.license.plan}}""")
p("Rezultatul conține cheia în clar (ex. LH-PRO-XXXX-XXXX-XXXX-XXXX). Trimite cheia clientului; el o introduce în LogHunter → License → Activate.")
p("Pentru abonament (30 de zile): plan = \"subscription\" și expiresInDays = 30. Poți cere și mai multe chei dintr-o dată: count = 5. maxDevices = 2 (implicit).")
p("Varianta locală (doar pentru testare, pe copia locală server/data/licenses.db — NU ajunge în baza live):", bold=True)
code("""cd C:\\LogHunter\\server
node src/admin-cli.js create --plan lifetime --email client@exemplu.md --note "manual"
node src/admin-cli.js create --plan subscription --days 30 --count 3
node src/admin-cli.js list --reveal        # arată cheile
node src/admin-cli.js show <licenseId> --reveal
node src/admin-cli.js stats""")
p("Atenție: baza locală (server/data/licenses.db) este doar copia de pe PC. Pentru chei valabile în producție folosește API-ul (secțiunea de mai sus) — sau copiază manual fișierul în loghunter-state (nu recomandat). Baza live are deja cheia de test pentru recenzorii Microsoft: LH-PRO-29VY-STA8-81VJ-N2WB.", italic=True, size=9.5)

# ---------- 8 ----------
h("8. Cum administrezi licențele (listă, revocare, extindere, dispozitive)")
p("Cu aceleași antete (Authorization: Bearer <token>):", bold=True)
table(["Acțiune", "Cerere", "Exemplu PowerShell"], [
    ["Listă licențe", "GET /admin/licenses?reveal=1", "Invoke-RestMethod \"https://loghunter-api.onrender.com/admin/licenses\" -Headers $h"],
    ["Detalii + dispozitive", "GET /admin/licenses/<id>", "Invoke-RestMethod \".../admin/licenses/lic_xxx?reveal=1\" -Headers $h"],
    ["Revocare (refund, abuz)", "POST /admin/licenses/<id>/revoke", "Invoke-RestMethod -Method Post \".../admin/licenses/lic_xxx/revoke\" -Headers $h"],
    ["Reactivare", "POST /admin/licenses/<id>/reinstate", "„"],
    ["Prelungire (abonament)", "POST /admin/licenses/<id>/extend  { days: 30 }", "-Body (@{days=30}|ConvertTo-Json) -ContentType application/json"],
    ["Șterge toate dispozitivele", "POST /admin/licenses/<id>/deactivate-all", "util după ce clientul schimbă PC-ul"],
    ["Statistici", "GET /admin/stats", "Invoke-RestMethod \".../admin/stats\" -Headers $h"],
], widths=[3.6, 5.2, 7.6], font_size=8.5)
p("unde $h = @{ Authorization = \"Bearer 7ed2cdf39f9a440d095d7d68c0fe3c490aa1d52ec07841ea\" }.")
p("Revocare automată: la refund/chargeback, Gumroad trimite ping „refunded” iar Paddle trimite un eveniment de ajustare — serverul revocă singur licența. Clientul păstrează accesul până la revalidare (grație).")
p("Mutarea pe alt PC: clientul apasă „Deactivate” în aplicație (License → dispozitive) sau îi rulezi deactivate-all; apoi poate activa pe alt PC.")

# ---------- 9 ----------
h("9. Cum schimbi prețurile și link-urile de checkout")
p("Aplicația nu are prețurile compilate: le citește, în această ordine, din: (1) serverul live /v1/pricing, (2) un fișier local %LOCALAPPDATA%\\LogHunter\\pricing.json (suprascriere), (3) ultima copie cache, (4) valorile incluse în build.")
numbered("Editează server/pricing.json (la rădăcina server/): câmpurile plans[].price, plans[].checkoutUrl, plans[].features etc.")
numbered("Fă commit și push pe GitHub — Render redeployează automat serverul, iar /v1/pricing servește noile valori.")
numbered("Actualizează prețurile și pe platformele de plată: Paddle (Catalog → Prices) și Gumroad (produs).")
numbered("Dacă vrei ca și valorile incluse în build să fie aceleași (fallback când serverul nu e disponibil): editează și src/LogHunter.Core/Resources/pricing.json și publică o versiune nouă (altfel aplicația folosește valorile vechi doar când e complet offline).")
p("Linkurile de checkout: checkoutUrl din pricing.json — pentru Lifetime link Gumroad (https://zozowave.gumroad.com/l/mhspry); pentru Monthly/Annual pagina https://damiansigata.github.io/loghunter/checkout.html?plan=monthly|annual (Paddle.js încarcă checkout-ul Paddle). Schimbarea linkurilor sau a prețurilor NU necesită rebuild.", size=9.5)

# ---------- 10 ----------
h("10. Cum publici o versiune nouă a aplicației")
numbered("Modifică codul și rulează testele: dotnet test tests/LogHunter.Core.Tests/LogHunter.Core.Tests.csproj -c Release și (în server/) node --test test/.")
numbered("Crește versiunea în src/LogHunter.App/LogHunter.App.csproj, src/LogHunter.Core/LogHunter.Core.csproj, tools/LogHunter.Cli/LogHunter.Cli.csproj; adaugă o secțiune „## [X.Y.Z]” în CHANGELOG.md.")
numbered("Rulează (cu PATH-ul dotnet din C:\\Users\\Zozoz\\dotnet-sdk): powershell -File scripts/release.ps1 -Version X.Y.Z -Channel stable — produce release/installer/LogHunter-Setup-X.Y.Z.exe, .msix, checksums.")
numbered("Pachetul pentru Store: powershell -File scripts/build-store-msix.ps1 -Version X.Y.Z → dist/installer/LogHunter-X.Y.Z-store.msix.")
numbered("GitHub → Releases → New release: tag vX.Y.Z, titlu „LogHunter X.Y.Z”, corpul din release/RELEASE-NOTES.md; încarcă LogHunter-Setup-X.Y.Z.exe, LogHunter-X.Y.Z.msix, SHA256SUMS.txt, RELEASE-NOTES.md.")
numbered("Gumroad → produsul mhspry → Content → Upload files → Computer files → încarcă noul installer; Click Save changes; apoi șterge fișierul vechi (dă click pe vechiul card → Delete / confirmă cu Save changes); verifică pe pagina publică „Includes: 1 file”.")
numbered("Microsoft Store → Partner Center → product 9PBTJHXX9PGP → Start update → Packages → Remove la pachetul vechi → upload LogHunter-X.Y.Z-store.msix → Save → Submit for certification.")
numbered("SourceForge importă automat noile release-uri GitHub (integrarea e configurată).")
numbered("Site: actualizează linkurile din docs/index.html (butoanele de download) → commit + push; copiază index.html și în repo-ul damiansigata.github.io (site-ul rădăcină).")

# ---------- 11 ----------
h("11. Cum actualizezi site-ul, serverul și variabilele Render")
bullet("editezi docs/*.html → git add/commit/push în DAMIANsigata/loghunter → GitHub Pages publică automat (site-ul /loghunter/). Pentru site-ul rădăcină (damiansigata.github.io) copiază fișierele în repo-ul cu același nume și fă push acolo.", "Site-ul: ")
bullet("modifici codul în server/ → git push pe main → Render redeployează automat. Poți forța manual: Render → loghunter-api → Manual Deploy → Deploy latest commit. Logs: Render → loghunter-api → Logs.", "Serverul: ")
bullet("Render → loghunter-api → Environment → Edit → modifici/adaugi variabile → „Save, rebuild, and deploy”. Variabilele importante sunt enumerate în secțiunea 6.", "Variabilele de mediu: ")
bullet("Render → loghunter-api → Settings → Custom Domain (dacă vei cumpăra loghunter.app sau alt domeniu).", "Domeniu: ")

# ---------- 12 ----------
h("12. Rotirea secretelor și a cheii de semnare")
p("ADMIN_TOKEN: schimbă valoarea în Render → Environment (și în server/.env dacă folosești serverul local) → Save, rebuild. Jumătate de minut.")
p("Gumroad: Settings → Advanced → Sign pings → Rotate (schimbă secretul) → copiază noul secret în Render GUMROAD_SIGNING_SECRET → redeploy.")
p("Paddle: Notifications → destinația webhook → regenerează cheia secretă (dacă oferă) → copiază în Render PADDLE_WEBHOOK_SECRET → redeploy. Dacă recreezi destinația, pune URL-ul https://loghunter-api.onrender.com/webhooks/paddle și selectează toate evenimentele.")
p("GITHUB_BACKUP_TOKEN: GitHub → Settings → Developer settings → Tokens (classic) → revocă vechiul → generează unul nou cu scope repo → Render GITHUB_BACKUP_TOKEN → redeploy.")
p("Cheia de semnare ECDSA (de obicei nu e nevoie): rulează în server/ cu variabilele PRIVATE_KEY_PATH / PUBLIC_KEY_PATH către alte fișiere → node src/init.js creează o pereche nouă; copiază cheia PUBLICĂ în src/LogHunter.Core/Resources/license-public-key.pem; pune cheia privată în Render PRIVATE_KEY_PEM; rebuild aplicație + release. Toți clienții vor trebui să treacă pe versiunea nouă (tokenurile vechi nu vor mai valida) — de aceea rotește cheia doar când e necesar.")

# ---------- 13 ----------
h("13. Ce faci dacă… (probleme frecvente)")
table(["Simptom", "Ce faci"], [
    ["Aplicația nu se activează / „serverul nu răspunde”", "Verifică https://loghunter-api.onrender.com/v1/health într-un browser. Dacă nu răspunde: Render → loghunter-api → Logs. Instanța Free poate dormi: primul request durează ~50 s. Workflow-ul GitHub Actions „license server keep-alive” dă ping la 10 min."],
    ["Aplicația rămâne în Free (mod offline)", "Normal când serverul e indisponibil. Datele sunt intacte; reîncearcă activarea."],
    ["Clientul a primit „This license key was not found”", "Cheia poate conține greșeli de tastare (spațiile/liniile sunt ignorate); verifică în admin /admin/licenses. Dacă lipsește, emite alta."],
    ["Clientul a schimbat PC-ul", "License → Deactivate în aplicație, sau POST /admin/licenses/<id>/deactivate-all."],
    ["Refund la Gumroad/Paddle", "Se revocă automat prin webhook; dacă nu, POST /admin/licenses/<id>/revoke."],
    ["Checkout-ul Paddle dă eroare", "Verifică în Paddle: contul e „live”, domeniul damiansigata.github.io e aprobat, „Default payment link” e https://damiansigata.github.io/loghunter/."],
    ["Render: deploy eșuat", "Logs → caută ultima eroare. Verifică variabilele (mai ales PRIVATE_KEY_PEM). Rulează „Manual Deploy → Deploy latest commit”."],
    ["Backup-ul DB nu se mai face", "Verifică GITHUB_BACKUP_TOKEN (expiră tokenul clasic dacă e revocat) și repo-ul DAMIANsigata/loghunter-state."],
    ["Reviewer Microsoft cere cheie de test", "LH-PRO-29VY-STA8-81VJ-N2WB (în nota de test a submisiei)."],
], widths=[5.2, 11.2], font_size=8.5)

# ---------- 14 ----------
h("14. Bani: payout, comisioane, taxe")
bullet("Paddle — payout prin transfer bancar în USD, prag $100, IBAN MD93ML022590000000008225, SWIFT MOLDMD2X, titular Damian Gherman, banca BC Moldindconbank S.A. (trimis și în verificare). Paddle este Merchant of Record: calculează și virează TVA-ul.")
bullet("Gumroad — payout în contul bancar (MDL) + PayPal conectat; Gumroad reține comisionul propriu și TVA unde se aplică.")
bullet("Microsoft Store — plățile Microsoft ajung după prag și după datele de payout din Partner Center (verifică că țara/contul sunt setate corect).")
bullet("Comisioane aproximative: Gumroad ~10%, Paddle ~5% + €0.50, Microsoft Store 15%.")
bullet("Taxele în Moldova: veniturile din vânzări trebuie declarate la autoritățile fiscale; păstrează rapoartele din Gumroad/Paddle/Partner Center.")

# ---------- 15 ----------
h("15. Harta fișierelor proiectului")
table(["Cale", "Ce conține"], [
    ["C:\\LogHunter\\src\\LogHunter.App", "interfața WPF (11 ecrane), App.xaml, Assets"],
    ["C:\\LogHunter\\src\\LogHunter.Core", "motoarele: Detection (reguli, corelare), Events, Licensing, Pricing, Reporting, Scanning, Update, Resources (rules.json, correlations.json, pricing.json, license-public-key.pem)"],
    ["C:\\LogHunter\\server", "serverul Node.js: src/ (server.js, config.js, db.js, licensing.js, webhooks.js, tokens.js, persistence.js, admin-cli.js), test/, pricing.json, releases.json, keys/ (cheia privată — secret), .env (secrete — nu se urcă)"],
    ["C:\\LogHunter\\installer", "LogHunter.iss (Inno Setup), msix/ (manifest, asset-uri)"],
    ["C:\\LogHunter\\scripts", "release.ps1, build-msix.ps1, build-store-msix.ps1, make-store-assets.py, make-store-screenshots.py, make-owner-manual.py"],
    ["C:\\LogHunter\\docs", "index.html, privacy.html, terms.html, refund.html, checkout.html, screenshots/, marketing/, publishing/, PUBLICATION-STATUS.md"],
    ["C:\\LogHunter\\tools\\LogHunter.Cli", "CLI-ul de analiză (tools/LogHunter.Cli)"],
    ["C:\\LogHunter\\tests", "teste xUnit"],
    ["C:\\LogHunter\\release", "artefactele ultimei versiuni (installer, msix, checksums, RELEASE-NOTES.md)"],
    ["C:\\LogHunter\\_testdata, _tools", "date/scratch temporar și scripturi interne (nu se urcă în Git)"],
    [".github/workflows/keepalive.yml", "ping la /v1/health din 10 în 10 minute"],
], widths=[5.0, 11.4], font_size=8.5)

# ---------- 16 ----------
h("16. Fișă de referință rapidă (comenzi)")
code("""# Starea serverului
curl https://loghunter-api.onrender.com/v1/health

# O cheie lifetime nouă (PowerShell)
$h = @{ Authorization = "Bearer 7ed2cdf39f9a440d095d7d68c0fe3c490aa1d52ec07841ea" }
Invoke-RestMethod -Method Post "https://loghunter-api.onrender.com/admin/licenses" -Headers $h `
  -ContentType "application/json" -Body (@{plan="lifetime"; email="client@exemplu.md"; note="manual"}|ConvertTo-Json)

# Listă licențe / revocare / prelungire / eliberare dispozitive
Invoke-RestMethod "https://loghunter-api.onrender.com/admin/licenses?reveal=1" -Headers $h
Invoke-RestMethod -Method Post "https://loghunter-api.onrender.com/admin/licenses/<id>/revoke" -Headers $h
Invoke-RestMethod -Method Post "https://loghunter-api.onrender.com/admin/licenses/<id>/extend" -Headers $h -ContentType "application/json" -Body (@{days=30}|ConvertTo-Json)
Invoke-RestMethod -Method Post "https://loghunter-api.onrender.com/admin/licenses/<id>/deactivate-all" -Headers $h

# Local (testare)
cd C:\\LogHunter\\server
node src/admin-cli.js list --reveal
node src/admin-cli.js create --plan lifetime --email test@exemplu.md
node src/admin-cli.js stats

# Teste
dotnet test C:\\LogHunter\\tests\\LogHunter.Core.Tests\\LogHunter.Core.Tests.csproj -c Release
cd C:\\LogHunter\\server ; node --test test/

# Build + release
powershell -File C:\\LogHunter\\scripts\\release.ps1 -Version X.Y.Z -Channel stable
powershell -File C:\\LogHunter\\scripts\\build-store-msix.ps1 -Version X.Y.Z""")

doc.add_paragraph()
p("— Sfârșitul manualului —", italic=True, color=MUTED)

doc.save(OUT)
print("saved", OUT)
