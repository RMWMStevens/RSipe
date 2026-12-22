# Where the seed data comes from

The CSV files here fill the ingredient catalogue. A row's `source` or `note` column names its source where there is one. The notices and licence texts are in [`THIRD-PARTY-NOTICES.md`](../../../THIRD-PARTY-NOTICES.md).

- **Open Food Facts** (© Open Food Facts contributors): the pack counts in the `reason` column of `20261222-label-changes.csv` (for example "milk in 6 of 16 packs"), and the packs labels were checked against. The database is under the [Open Database License](https://opendatacommons.org/licenses/odbl/1-0/) (ODbL), the product photos under [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/).
- **NEVO-online 2025/9.0** (RIVM, CC BY 4.0): the foods and the links to them.
- **Portie-online 2026/2.1** (RIVM, CC BY 4.0): piece weights and a cup weight in the Dutch files.
- **USDA FoodData Central** (CC0): cup weights.
- **USDA FoodKeeper** (CC0): freshness days.
- **Voedingscentrum:** allergens.
- **checkjebon** (MIT) and shop products: pack sizes.
