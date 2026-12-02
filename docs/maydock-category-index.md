# MayDock offline category index

Generated on 2026-11-29 for MayBi. The bundled `Assets/maydock-categories.tsv.gz` is UTF-8 text with one category (`A` application, `G` game), a tab, and a normalized name per line. The index contains factual names only, no game descriptions, executable files, launch commands, artwork or account data.

Sources:

- [Windows Package Manager community repository](https://github.com/microsoft/winget-pkgs) (MIT), via [Stephan van Rooij's MIT-licensed index](https://github.com/svrooij/winget-pkgs-index), `https://raw.githubusercontent.com/svrooij/winget-pkgs-index/main/index.v2.csv`. The index license is included in `licenses/WINGET-INDEX-LICENSE.txt`.
- [Wikidata structured data](https://www.wikidata.org/wiki/Wikidata:Data_access) (CC0), via the public [Wikidata Query Service](https://www.wikidata.org/wiki/Wikidata:SPARQL_query_service). English and Russian labels of items directly identified as video games (`wdt:P31 wd:Q7889`) were requested in three bounded CSV queries. Coverage is broad, not exhaustive; it is a point-in-time name index, not a game store or definitive software classifier.

The generator `tools/Generate-MayDockCategoryIndex.py` accepts the application index CSV followed by one or more game CSV files. The app loads only compact name hashes on first use of category sorting. Known Windows system/utility/application names, scheme and installation evidence, and user category overrides complement the text index. Unknown names remain Other. No user-installed application data is sent to the source services.
