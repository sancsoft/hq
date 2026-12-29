<p align="center">
  <img src="docs/HQ_logo.svg" alt="HQ" width="180">
</p>

<div align="center">

[![HQ CI](https://github.com/sancsoft/hq/actions/workflows/ci.yaml/badge.svg)](https://github.com/sancsoft/hq/actions/workflows/ci.yaml)
[![HQ CD](https://github.com/sancsoft/hq/actions/workflows/cd.yaml/badge.svg)](https://github.com/sancsoft/hq/actions/workflows/cd.yaml)

</div>

---

<p align="center"> Staff time, project, and billing management
    <br> 
</p>

## 📝 Table of Contents
- [About](#about)
- [Getting Started](#getting_started)
- [Built Using](#built_using)
- [Authors](#authors)
- [Acknowledgments](#acknowledgement)

## 🧐 About <a name = "about"></a>
HQ is a web application for managing staff time, projects, and billing for a Sanctuary Software Studio, Inc. Staff record time against charge codes on timesheets and planning points, project managers review and accept that time in weekly Project Status Reports (PSRs), and administrators manage clients, quotes, projects, invoices, holidays, and staff. Authentication is handled by Keycloak, and recurring work such as PSR generation, time capture, and reminder emails runs as background jobs.

## 🚀 Getting Started <a name = "getting_started"></a>
See [DEVELOP.md](DEVELOP.md) for a quick start guide to setting up a fully local development environment.

## ⛏️ Built Using <a name = "built_using"></a>
- [PostgreSQL](https://www.postgresql.org/) - Database
- [ASP.Net](https://dotnet.microsoft.com/en-us/apps/aspnet) - Server Environment
- [Angular](https://angular.dev/) - Client Environment
- [Keycloak](https://www.keycloak.org/) - Identity and Access Management
- [Hangfire](https://www.hangfire.io/) - Background Job Processing
- [Entity Framework Core](https://learn.microsoft.com/en-us/ef/core/) - ORM


## ✍️ Authors <a name = "authors"></a>
- [@rmaffitsancsoft](https://github.com/rmaffitsancsoft) - Core architecture and planning

See also the list of [contributors](https://github.com/sancsoft/hq/contributors) who participated in this project.

## 🎉 Acknowledgements <a name = "acknowledgement"></a>
- [Trunk Based Development](https://trunkbaseddevelopment.com/)
- [The Documentation Compendium](https://github.com/kylelobo/The-Documentation-Compendium)