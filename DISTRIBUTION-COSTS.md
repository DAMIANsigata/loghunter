# LogHunter — Distribution Cost Analysis

**Prepared for:** Damian Gherman (seller based in the Republic of Moldova, selling internationally)
**Date:** 21 December 2026
**Currency:** EUR unless stated. Prices marked *(verify)* could not be confirmed on an official page at the time of writing — check before you commit money.

This document separates **mandatory** costs (needed to sell/distribute) from **optional** costs (signing, ads, promotion) and shows what each platform pays out to a Moldova-based seller.

---

## 1. Executive summary

| Item | Cost | Mandatory? |
|---|---|---|
| Microsoft Store developer registration | **€0** – registration fees waived in 2026 (former $19 individual / $99 company) | Only if you publish on the Store |
| Gumroad account | **€0** + 10% + $0.50 per direct sale (30% for Discover sales) | Only if you use Gumroad (recommended for Pro Lifetime) |
| Paddle account | **€0** monthly + 5% + $0.50 per transaction | Only if you use Paddle (recommended for subscriptions) |
| GitHub Releases + public issue tracker | **€0** | Free edition distribution |
| Product Hunt launch | **€0** (ads from $250 optional) | Optional |
| SourceForge / AlternativeTo / Softpedia / MajorGeeks listings | **€0** basic (optional paid priority/promotion) | Optional |
| Domain name (`.com`) | **~€10–15 / year** *(verify at registrar)* | Recommended |
| Website hosting | **€0** on GitHub Pages / Cloudflare Pages free tiers | Optional (free tier is enough) |
| Licensing API hosting (VPS) | **€3.79–4.49 / month** (Hetzner CX22, ex-VAT) or a free tier | Recommended for Paid licenses |
| Email (support/license delivery) | **€0** free tier (e.g. Zoho Mail free / Gmail) | Optional |
| Code signing — Azure Artifact Signing | **$9.99 / month** (Basic, 5,000 signatures) | Optional; **eligibility for a Moldova-based individual is doubtful** (see §5) |
| Code signing — OV/EV certificate | **~€289 / year** (EV, 1-year; ~€243/yr on 3 years) | Optional alternative |
| Moldova company registration (ÎI), if you want a business entity | **364 MDL** standard (24 h) / **1,456 MDL** expedited (4 h) | Optional for individuals; needed for a company bank/merchant profile |

**Minimum viable monthly cost: €0 fixed + platform fees** (Gumroad/Paddle accounts, GitHub, free hosting, domain paid yearly).
**Recommended monthly cost: ~€10–20** (domain amortised ≈ €1.1/mo + VPS ≈ €4.5/mo + an email free tier) plus optional signing (≈ €10/mo if eligible, otherwise ≈ €24/mo amortised certificate).

---

## 2. Platform registration costs

| Platform | Registration | Source (checked 21 Dec 2026) |
|---|---|---|
| **Microsoft Store / Partner Center** | **Free for individual and company accounts.** The $19 (individual) and $99 (company) onboarding fees are waived in the new experience. | [learn.microsoft.com/windows/apps/publish/partner-center/open-a-developer-account](https://learn.microsoft.com/en-us/windows/apps/publish/partner-center/open-a-developer-account), [Windows Developer Blog 7 May 2026](https://blogs.windows.com/windowsdeveloper/2026/05/07/publish-to-microsoft-store-as-a-company-now-with-free-registration-and-faster-onboarding/) |
| **Gumroad** | Free account; payout method required to publish. | [gumroad.com/pricing](https://gumroad.com/pricing) |
| **Paddle** | No monthly/setup fee; pay per transaction. Seller onboarding requires KYC (individual or company). | [paddle.com/pricing](https://www.paddle.com/pricing) |
| **GitHub** (Releases, issues, Actions) | Free for public repositories. | [github.com/pricing](https://github.com/pricing) |
| **Product Hunt** | Free to launch, comment and win Product of the Day; featuring is curated (not purchasable). Ads start at $250. | [help.producthunt.com – Launch FAQ](https://help.producthunt.com/en/articles/17734646-8-launch-faq-and-myths), [Ad campaigns](https://help.producthunt.com/en/articles/7950405-ad-campaigns) |
| **SourceForge** | Vendor registration + product submission form; free basic listing, paid promotion available. | [sourceforge.net/software/vendors/new](https://sourceforge.net/software/vendors/new) *(verify free tier in the form)* |
| **AlternativeTo** | Free; account + e-mail verification; review backlog; optional paid priority review. | [alternativeto.net/faq](https://alternativeto.net/faq/) |
| **Softpedia** | Free submission form / PAD file; editors review; requires stable build, screenshots, EULA/privacy policy. | [softpedia.com/user/submit.shtml](https://www.softpedia.com/user/submit.shtml) |
| **MajorGeeks** | Free; e-mailed submission (`mgnews@majorgeeks.com`), manual review, queue. | [MajorGeeks forum guidance](https://forums.majorgeeks.com/threads/can-i-submit-an-app.326463/) |

---

## 3. Marketplace commissions and payment processing

| Channel | Fee (official, Dec 2026) | Notes |
|---|---|---|
| **Microsoft Store** | **15%** Store Fee on net receipts for non-game apps when using Microsoft's commerce engine (developer keeps 85%); **0%** if the app uses its own commerce platform for non-gaming apps. | App Developer Agreement FY26 (§ Store Fee) |
| **Gumroad** – direct sale (seller's profile / direct link) | **10% + $0.50** per transaction; Gumroad's help page states card processing (**2.9% + $0.30**) and PayPal fees are **not included** in that figure. | [gumroad.com/help/article/66-gumroads-fees](https://gumroad.com/help/article/66-gumroads-fees) |
| **Gumroad** – Discover marketplace sale | **flat 30%** (includes processing). | same page |
| **Gumroad** – bank payout (Moldova) | No payout fee stated for bank payouts. | [Getting paid by Gumroad](https://gumroad.com/help/article/13-getting-paid) |
| **Gumroad** – PayPal payout | **2% payout fee**, USD, 1–3 business days. | same page |
| **Paddle** (Paddle Billing, merchant of record) | **5% + $0.50** per Checkout transaction (card, PayPal, other). No monthly fee. Invoicing (bank transfer) 3.5% *(per third-party summary — verify)*. Products under $10 are custom-priced. | [paddle.com/pricing](https://www.paddle.com/pricing), [paddle.com/paddle-101](https://www.paddle.com/paddle-101) |
| **PayPal** (direct, you are the merchant) | PayPal's own merchant fee schedule (depends on account country/volume) — check paypal.com. You also become responsible for VAT. | [paypal.com](https://www.paypal.com/) |
| **Stripe** | Not available for Moldova-based accounts (Moldova is not on Stripe's supported-country list). | [stripe.com/global](https://stripe.com/global) |

### What a sale actually nets you

| Sale | Paddle (5% + $0.50) | Gumroad direct (10% + $0.50; + 2.9% + $0.30 processing) | Gumroad Discover (30%) | Microsoft Store (15%) |
|---|---|---|---|---|
| **Pro Lifetime €29.99** | ≈ **€27.99** (5% = €1.50 + $0.50) | ≈ **€25.3** with processing (€26.5 without) | ≈ €21.0 | ≈ €25.49 |
| **Pro Monthly €5.99** | ≈ **€5.19** (€0.30 + $0.50) | ≈ **€4.6** with processing | ≈ €4.19 | ≈ €5.09 |
| **Pro Annual €49.99** | ≈ **€46.99** (€2.50 + $0.50) | ≈ **€42.6** with processing | ≈ €35.0 | ≈ €42.49 |

*(Paddle's $0.50 is USD and converted at Paddle's rate; figures ignore FX/rounding and payout costs.)*

Observations: Paddle is the cheapest for subscriptions and handles VAT as merchant of record; Gumroad is the simplest for a one-time lifetime key and pays out to Moldovan banks in MDL; Store payouts for Moldova are not yet confirmed (§4).

---

## 4. Moldova payout eligibility (verified where possible)

| Provider | Can a Moldova-based seller get paid? | Payout details | Status |
|---|---|---|---|
| **Gumroad** | **Yes** | Bank payout in **MDL**, local minimum **500 MDL**; the threshold is the larger of **$100 USD** and the local minimum. PayPal payout (USD, 2% fee) where bank payouts are unavailable. | **Verified** on Gumroad's official "Getting paid by Gumroad" page (country table row: Moldova – MDL (min 500)). |
| **Paddle** | **Most likely yes – not explicitly listed as unsupported** | Paddle pays sellers by bank transfer or Payoneer (per Paddle help/3rd-party summaries). Payout details are collected during onboarding/KYC. | **Verify in Paddle onboarding**: Moldova does not appear on Paddle's official "unsupported countries" list, but Paddle does not publish a per-country payout table publicly. |
| **Microsoft Store (Partner Center)** | **Unconfirmed – Moldova is not in the official payout table** | Payouts via ACH/SEPA, wire transfer, or PayPal in select countries; threshold $50. The official "Payment thresholds, methods, and time frames" table (last updated 2025-10-23) lists Monaco, Mongolia, Montenegro, Morocco… but **no Moldova row**. | **Verify with Microsoft support / Partner Center** before relying on Store payouts. Moldova *is* a supported Store consumer market. |
| **PayPal** | **Yes** – Moldova is in PayPal's "send, receive and withdraw" feature set | Balances in USD/EUR (MDL is not a PayPal balance currency); withdraw to your Moldindconbank card/account. | Verified via PayPal-derived country list (updated Sep 2026); check your PayPal account's country page. |
| **Stripe** | **No** | – | Moldova is not a supported Stripe country. |
| **Payoneer / Wise** | Not verified in this analysis | Often used as a Paddle payout route; Wise Business availability in Moldova must be checked. | *(verify)* |

**Settlement to the seller's bank:** Gumroad pays MDL to a Moldovan bank account (Moldindconbank account in this case); Paddle pays bank transfer/Payoneer in EUR/USD; PayPal withdraws USD/EUR to a Moldovan card. The **Paynet card** is a local card/wallet — it is not a Gumroad/Paddle payout destination; use the Moldindconbank account as payout account. See `docs/publishing/PAYMENT-SETUP.md`.

---

## 5. Code signing

| Option | Price (Dec 2026) | Who can use it | Notes |
|---|---|---|---|
| **Azure Artifact Signing** (formerly Trusted Signing) | **$9.99/month** Basic (5,000 signatures/month; $0.005 per extra signature); Premium $99.99/month | Publicly trusted certificates to organisations in 12 countries (US, Canada, EU, UK, Australia, NZ, Japan, South Korea, Singapore, Switzerland, Norway, Israel). **Individuals only if based in the US or Canada** (per Nov 2026 third-party summary). | For a Moldova-based **individual** this may not be available — verify in Azure. For a Moldova **company** (SRL/ÎI) ask Microsoft whether Moldova is covered; if not, use a certificate. |
| **OV / EV code-signing certificate** (public CA) | EV ≈ **€289 net / year** (≈ €243/yr on a 3-year term, vendor quote); OV usually cheaper | Anyone who passes CA identity verification (individual or company) | EV used to bypass SmartScreen instantly; since 2024 EV builds reputation like OV. |
| **No signing** | €0 | – | SmartScreen shows "Unknown publisher" until reputation builds; Microsoft Store uploads don't need your signature (the Store re-signs). |

Sources: [Azure Artifact Signing pricing](https://azure.microsoft.com/en-us/pricing/details/artifact-signing/), [Code signing options for Windows app developers](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options), [My-SSL summary (Nov 2026)](https://my-ssl.com/en/learn/azure-trusted-signing-vs-code-signing-certificate), [Klarseal EV price comparison](https://klarseal.com/en/compare/azure-artifact-signing-vs-ev-code-signing/).

---

## 6. Hosting, domain and infrastructure

| Item | Typical cost | Notes |
|---|---|---|
| Domain `.com` | **~€10–15 / year** (varies by registrar) | Needed for the privacy/terms URLs, the API (`api.loghunter.app`) and the landing page. *(Check current registrar price.)* |
| Static website (landing, privacy policy, terms, docs) | **€0** — GitHub Pages, Cloudflare Pages, Netlify free tier | A single-page site is enough for Store/Gumroad/Paddle listings. |
| Licensing API | **€0** to **€4.49 / month** | Node.js + SQLite runs on the smallest VPS: Hetzner CX22 €3.79–4.49/month ex-VAT (2 vCPU, 4 GB RAM, 40 GB NVMe, EU locations) — the API uses < 100 MB RAM. Alternatively a free-tier VM/container; HTTPS via Caddy (free Let's Encrypt). |
| Backup of server DB | included | Nightly copy of `licenses.db` to your PC/cloud (a few KB). |
| Transactional email (license delivery/support) | **€0** free tier (e.g. Zoho Mail free, Gmail) | The server's optional `LICENSE_DELIVERY_WEBHOOK` can call a free email API / Zapier free plan. |
| Product analytics | €0 | LogHunter sends no telemetry; use platform dashboards (Gumroad/Paddle/Store) instead. |

VPS price sources: [Hetzner CX22 pricing 2026 (usehcm)](https://usehcm.com/hetzner-pricing/cx22), [saaseuro (Nov 2026)](https://saaseuro.com/deals/hetzner/).

---

## 7. Optional marketing costs

| Item | Cost | Notes |
|---|---|---|
| Product Hunt launch | **€0** | Free to launch; featuring is curated; never buy upvotes. Optional self-serve ads from **$250**. |
| AlternativeTo priority review | small one-time fee *(amount in their form)* | Optional queue jump; basic submission free. |
| Microsoft Store ads | pay-per-click (budget variable, minimum spend set by you) | Optional; useful after listings are live. |
| Gumroad Discover | 30% fee per Discover sale | Optional visibility inside Gumroad. |
| Indie launch promotion (newsletters, Reddit, X/LinkedIn posts) | €0–€100 | Organic posting is free; paid boosts are optional. |
| Press/outreach e-mails | €0 | Templates in `docs/marketing/PRESS-KIT.md`. |

---

## 8. Tax and legal notes (Moldova)

- **Selling through Paddle or Gumroad (merchant of record):** the MoR calculates, collects and remits VAT/sales tax on B2C sales (EU, UK, etc.) and pays you the net amount — you are not required to register for EU VAT for those sales.
- **Selling directly (PayPal):** as a **non-EU** business selling digital services to EU consumers you must charge destination VAT and report through the **EU non-Union OSS** scheme, registered in one EU Member State. The €10,000 threshold belongs to the Union scheme and is **not** available for the non-Union scheme — as a non-EU supplier you are in scope from the first EU consumer sale. Sources: [EU OSS – Register to OSS](https://vat-one-stop-shop.ec.europa.eu/one-stop-shop/register-oss_en), [Non-Union scheme (Revenue Ireland)](https://www.revenue.ie/en/vat/vat-ecommerce/non-union-scheme/index.aspx).
- **Business registration (optional for a solo individual):** Întreprindere Individuală (ÎI) — state registration fee **364 MDL** (24 h) or **1,456 MDL** (express, 4 h). Sources: [ASP – Înregistrare ÎI](https://www.asp.gov.md/ro/servicii/persoane-juridice/inregistrare-afacere/211-3-ii), [trade.gov.md](https://trade.gov.md/ro/articles/inregistrarea-de-stat-a-persoanei-juridice).
- This is not tax advice; confirm with an accountant in Moldova.

---

## 9. Estimated monthly operating cost

| Scenario | Fixed monthly | Notes |
|---|---|---|
| **A – Launch with zero fixed cost** | **€0** (+ ~€1/mo domain amortised) | GitHub Releases + free static site (GitHub Pages) + Gumroad only. Licensing API on a free tier or your PC for testing. Platform fees per sale (Gumroad 10% + $0.50, or Paddle 5% + $0.50). |
| **B – Recommended small business setup** | **≈ €6–16 / month** | Domain ≈ €1.1/mo + VPS ≈ €4.5/mo + optional email €0 + optional Azure Artifact Signing $9.99/mo (if eligible; otherwise see the certificate) |
| **C – With certificate instead of Azure signing** | **≈ €29 / month** | Domain €1.1 + VPS €4.5 + EV certificate ≈ €289/yr ≈ €24/mo (spread) |
| **D – With optional ads** | **+ €0–€230 / month** | Product Hunt ads from $250 one-off; Store ads PPC by budget |

**One-off costs:** code-signing certificate (if used) ≈ €289; company registration (optional) 364 MDL; it costs €0 to create the Store, Gumroad, Paddle, GitHub and Product Hunt accounts.

**Break-even** (Scenario B at ≈ €6/month with 0 marketing): about **1 Pro Lifetime sale per month** via Paddle (net ≈ €27.99) covers the infrastructure. With Scenario C (≈ €29/mo): 2 lifetime sales per month.

---

## 10. Mandatory vs optional — quick reference

| Mandatory to distribute | Optional |
|---|---|
| GitHub account (free) for the Free edition | Microsoft Store listing (free account, but Moldova payout unconfirmed) |
| One payment channel to sell Pro: Gumroad and/or Paddle | Code signing (≈ $9.99/mo or ≈ €289/yr) |
| Privacy policy, Terms, EULA, refund policy (included in this repo) | Custom domain and landing page |
| Working licensing API when selling Pro (VPS ≈ €4.5/mo or free tier) | Product Hunt / directory listings / ads |
| Tax compliance for direct sales (MoR platforms handle it for you) | Company registration (ÎI/SRL) |

---

## 11. Sources (official pages, checked 21 December 2026)

1. Microsoft Learn – Open a developer account (registration fees waived): https://learn.microsoft.com/en-us/windows/apps/publish/partner-center/open-a-developer-account
2. Windows Developer Blog (7 May 2026) – company fee $99 removed: https://blogs.windows.com/windowsdeveloper/2026/05/07/publish-to-microsoft-store-as-a-company-now-with-free-registration-and-faster-onboarding/
3. Microsoft Learn – Free developer registration for individuals ($19 waived): https://learn.microsoft.com/en-us/windows/apps/publish/whats-new-individual-developer
4. Microsoft Store App Developer Agreement FY26 (Store Fee 15% apps / 12% games): https://cdn-dynmedia-1.microsoft.com/is/content/microsoftcorp/microsoft/store/documents/legal/ada/fy26/MS.Store.ADAv8.11.US.EN.pdf
5. Microsoft Learn – Payment thresholds, methods, and time frames (last updated 2025-10-23; Moldova not listed): https://learn.microsoft.com/en-us/partner-center/marketplace-offers/payment-thresholds-methods-timeframes
6. Microsoft Learn – Define markets for add-on (Moldova listed as a Store market): https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/add-on/market-selection
7. Paddle – Pricing (5% + 50¢): https://www.paddle.com/pricing
8. Paddle – Which countries are supported (Moldova not in the unsupported list): https://www.paddle.com/help/start/intro-to-paddle/which-countries-are-supported-by-paddle
9. Gumroad – Fees (10% + $0.50; 30% Discover; processing 2.9% + $0.30 not included): https://gumroad.com/help/article/66-gumroads-fees
10. Gumroad – Getting paid (Moldova: MDL, min 500; PayPal 2%): https://gumroad.com/help/article/13-getting-paid
11. Gumroad – Pricing page: https://gumroad.com/pricing
12. Azure Artifact Signing – Pricing ($9.99 Basic): https://azure.microsoft.com/en-us/pricing/details/artifact-signing/
13. Microsoft Learn – Code signing options for Windows app developers: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options
14. My-SSL (Nov 2026) – Artifact Signing eligibility summary: https://my-ssl.com/en/learn/azure-trusted-signing-vs-code-signing-certificate
15. Klarseal – EV certificate price comparison (€289/yr): https://klarseal.com/en/compare/azure-artifact-signing-vs-ev-code-signing/
16. Product Hunt Help – Launch FAQ (free) and Ad campaigns ($250): https://help.producthunt.com/en/articles/17734646-8-launch-faq-and-myths · https://help.producthunt.com/en/articles/7950405-ad-campaigns
17. AlternativeTo FAQ (free, review backlog, paid priority): https://alternativeto.net/faq/
18. Softpedia submission page: https://www.softpedia.com/user/submit.shtml
19. MajorGeeks forum – how to submit (e-mail): https://forums.majorgeeks.com/threads/can-i-submit-an-app.326463/
20. SourceForge vendor form: https://sourceforge.net/software/vendors/new
21. PayPal payout countries (Moldova: send, receive and withdraw): https://getpaidatlas.com/guides/paypal-receive-money-countries
22. Stripe global availability: https://stripe.com/global
23. Hetzner CX22 price 2026: https://usehcm.com/hetzner-pricing/cx22
24. EU VAT OSS – Register to OSS (non-Union scheme): https://vat-one-stop-shop.ec.europa.eu/one-stop-shop/register-oss_en
25. Moldova ASP – ÎI registration fees: https://www.asp.gov.md/ro/servicii/persoane-juridice/inregistrare-afacere/211-3-ii
