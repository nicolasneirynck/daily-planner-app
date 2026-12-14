# Teststrategie

Dit is de geldende projectbrede richtlijn voor developers en AI-agents van Daily Planner. Ze beschrijft welk bewijs we met tests zoeken, hoe we tests organiseren en wanneer we ze uitvoeren. De huidige applicatie is een online MVP met Blazor WebAssembly, een ASP.NET Core API, applicatieservices, EF Core en PostgreSQL. [Architectuur](architecture.md) en [lokale uitvoercommando's](../README.md#development--testing) geven aanvullende technische context.

## Inhoud

- [Doel en uitgangspunten](#doel-en-uitgangspunten)
- [Welk bewijs levert een test?](#welk-bewijs-levert-een-test)
- [Testselectie en overlap](#testselectie-en-overlap)
  - [Risicogedreven testselectie](#risicogedreven-testselectie)
  - [Overlap en redundantie](#overlap-en-redundantie)
  - [Nieuwe en bestaande tests](#nieuwe-en-bestaande-tests)
  - [Evolutie van tests](#evolutie-van-tests)
- [Testkwaliteit en organisatie](#testkwaliteit-en-organisatie)
- [Uitvoering en verslaglegging](#uitvoering-en-verslaglegging)
  - [AI-ondersteunde testuitvoering](#ai-ondersteunde-testuitvoering)
- [Toekomstige aandachtspunten](#toekomstige-aandachtspunten)
- [Bronnen](#bronnen)

## Doel en uitgangspunten

De prioriteiten zijn, in volgorde: **gegevensintegriteit en veiligheid** (onder meer gegevensbehoud en toegang per gebruiker), **functionele betrouwbaarheid en regressiebescherming**, en **duurzame evolueerbaarheid** van de testsuite. Snelle feedback en beheersbare kosten ondersteunen die doelen.

- Kies testinspanning op basis van risico en ontwikkelfase. Bescherm ernstige risico's zoals ongeautoriseerde toegang en gegevensverlies ook tijdens de MVP-fase gericht. Een beperkt restrisico met geringe impact mag bewust worden geaccepteerd.
- Zoek voldoende vertrouwen, geen maximaal aantal tests, vaste verhouding tussen testtypes of verplicht coveragepercentage. Coverage helpt mogelijke gaten te vinden; het zegt op zichzelf niets over de kwaliteit van assertions.
- De gegevensgerichte en interactieve applicatie heeft een natuurlijke nadruk op integratietests. De *Testing Trophy* is inspiratie, geen voorgeschreven vorm. Kleine tests blijven geschikt voor afzonderlijke logica; gebruik E2E selectief.
- Weeg extra zekerheid steeds af tegen schrijfwerk, uitvoering, diagnose, instabiliteit en onderhoud. Herbeoordeel de strategie wanneer risico, architectuur of werkelijk gebruik wezenlijk verandert.

## Welk bewijs levert een test?

Een label beschrijft een verantwoordelijkheid, geen automatische garantie van een project- of klassenaam. Benoem bij een test welke onderdelen echt deelnemen en welke zijn vervangen.

| Vorm | Primaire verantwoordelijkheid | Grens van het bewijs en huidig projectvoorbeeld |
|---|---|---|
| Unit | Afzonderlijke businessregels, berekeningen, invarianten en toestandsovergangen. | [StepPlanShould](../tests/Planning.Domain.Tests/PlannedActivities/StepPlanShould.cs) controleert stapvolgorde, niet database of HTTP. |
| Service-integratie | Applicatielogica, gebruikersgebonden selectie, opslag, relaties en transacties met echte PostgreSQL wanneer deze relevant zijn. | [CreateActivityShould](../tests/Planning.Services.Tests/PlannedActivities/CreateActivityShould.cs) gebruikt een echte database en een fake gebruikerscontext; daarmee is de echte authenticatieketen niet bewezen. |
| Persistence-integratie | Migraties, gegevensbehoud en relevante databaseconstraints. | [RemovePlanningSoftDeletesShould](../tests/Planning.Persistence.Tests/Migrations/RemovePlanningSoftDeletesShould.cs) controleert migratiegedrag, niet de volledige gebruikersflow. |
| API | Routing, HTTP-contract, requestvalidatie, authenticatie, autorisatie, statuscodes en fouten. | [CreateShould](../tests/Planning.Server.Tests/PlannedActivities/CreateShould.cs) gebruikt de HTTP-pipeline, maar vervangt planningservices en authenticatie; de echte service en cookieketen vallen buiten die tests. |
| UI-component | Rendering, interactie, formulieren, feedback en samenwerking van componenten. | [PlannedActivityCreationShould](../tests/Planning.Client.Tests/Pages/DayPlanning/PlannedActivityCreationShould.cs) gebruikt bUnit met vervangen API-client; dit bewijst geen echte browser of backend. |
| API-client | Requestopbouw, serialisatie, responseverwerking en foutafhandeling aan clientzijde. | [DayPlanningApiClientShould](../tests/Planning.Client.Tests/DayPlanning/DayPlanningApiClientShould.cs) gebruikt een nagebootste HTTP-handler, geen echte server. |
| E2E | Kritieke gebruikersreizen door de relevante volledige keten. | [DayPlanningJourneyShould](../tests/Planning.E2E.Tests/DayPlanningJourneyShould.cs) gebruikt Chrome, server en PostgreSQL. Eén reis bewijst niet alle varianten of foutpaden. |
| Statische analyse en manuele testing | Aanvullende controles, exploratie en usability, vooral waar automatisering niet kostenefficiënt is. | Ze vervangen noodzakelijke geautomatiseerde regressiebescherming niet. |

De zes bestaande testprojecten zijn `Planning.Domain.Tests`, `Planning.Services.Tests`, `Planning.Persistence.Tests`, `Planning.Server.Tests`, `Planning.Client.Tests` en `Planning.E2E.Tests`. Eén project mag meerdere testvormen bevatten; `Client.Tests` bevat bijvoorbeeld component- én API-clienttests. Een servicetest kan eveneens geïsoleerd of met echte opslag zijn. Het *werkelijke* testarrangement bepaalt het bewijs.

## Testselectie en overlap

### Risicogedreven testselectie

Gebruik bij een betekenisvolle testkeuze deze vragen:

1. Welk waarneembaar probleem en welke foutoorzaak willen we detecteren? Hoe groot zijn impact en, voor zover bekend, waarschijnlijkheid?
2. Welk laagste niveau kan die fout betrouwbaar waarnemen? Welke echte afhankelijkheden zijn daarvoor nodig?
3. Welke bestaande test beschermt dit al, met welke begintoestand, actie en observatie? Wat voegt een andere test toe?
4. Weegt de aanvullende zekerheid op tegen uitvoering en onderhoud? Welke bescherming of welk restrisico blijft over als we geen test toevoegen?

Risico's met **hoge** impact, zoals toegang tot andermans planning of blijvend verkeerd opgeslagen voortgang, vragen grondige, gerichte automatisering en zo nodig bewijs op meerdere niveaus. Voor **middelgrote** risico's, zoals een verkeerde planningweergave, dek je de belangrijkste scenario's en foutpaden af. Bij **lage** impact kan beperkte automatisering, manuele controle of bewust geen afzonderlijke test passend zijn. Dit zijn kwalitatieve keuzes, geen scoresysteem; de feitelijke defectkans is niet gemeten.

Kies relevante equivalentieklassen, grenswaarden, foutpaden en toestandsovergangen. Niet iedere methode, klasse, wijziging of acceptatievoorwaarde vraagt een aparte automatische test.

### Overlap en redundantie

Een extra niveau rechtvaardigt op zichzelf geen duplicatie: overlap heeft waarde als een andere foutoorzaak, dependency, grens of observatie wordt gecontroleerd. Herhaal invoervarianten niet systematisch op elk niveau.

**Voorbeeld — activiteit verplaatsen.** Een servicetest met PostgreSQL kan bewaken dat de activiteit op de nieuwe dag en in het nieuwe tijdsblok wordt opgeslagen, zonder een tweede activiteit achter te laten. Een componenttest kan controleren dat de UI na de respons de juiste dag toont. Een E2E-test kan een representatieve gebruikersreis door browser, API en opslag bewaken. Voeg elk van deze tests alleen toe wanneer het aanvullende bewijs de kosten rechtvaardigt. Een HTTP-test met een recording service bewijst de daadwerkelijke opslag niet.

### Nieuwe en bestaande tests

Wanneer bescherming ontbreekt, kies bewust tussen een bestaande test **behouden, uitbreiden of parameteriseren**, een test **toevoegen of wijzigen**, of tests **splitsen, verplaatsen, vervangen of verwijderen**. Uitbreiden is geen automatische voorkeur: een aparte test kan duidelijker zijn. Verwijder bewijs alleen als het risico of gedrag vervalt of gelijkwaardige bescherming aantoonbaar elders bestaat. Onderzoek bij een ontsnapt defect eerst waarom de suite het miste, bijvoorbeeld door een ontbrekend scenario, zwakke assertion, vervangen grens of instabiele test. Voeg bescherming toe op het niveau dat de oorzaak betrouwbaar kan zien.

### Evolutie van tests

Bij een **functionele wijziging** heroverweeg je oud en nieuw gedrag en nieuwe risico's. Bij **refactoring** blijven tests van stabiele gedragscontracten in principe ongewijzigd; veel brekende tests kunnen op implementatiekoppeling wijzen. Bij een **architectuurwijziging** heroverweeg je de grenzen en behoud je tests waarvan het bewijs relevant blijft. Onderbouw betekenisvolle testwijzigingen proportioneel met het risico, bestaande bescherming, gekozen actie en gewonnen of verloren zekerheid. Kleine wijzigingen vragen geen zware administratie.

## Testkwaliteit en organisatie

- Schrijf Engelstalige testcode. Maak bedoeling, relevante conditie en verwachte uitkomst herkenbaar. Gebruik Arrange–Act–Assert wanneer dat helpt. Geef elke test één coherente doelstelling; meerdere assertions mogen samen hetzelfde resultaat bewijzen. Controleer waar mogelijk waarneembare output, toestand en relevante bijwerkingen. Test interne interacties wanneer die onderdeel van het contract zijn.
- Houd tests leesbaar, onafhankelijk, deterministisch en efficiënt. Een falende test moet diagnose mogelijk maken. Wisselend falende tests zijn kwaliteitsproblemen: onderzoek timing, gedeelde toestand en infrastructuur in plaats van ze alleen opnieuw uit te voeren tot ze slagen.
- Gebruik `[Theory]` met bijvoorbeeld `[InlineData]` voor relevante varianten met dezelfde bedoeling; `[Fact]` voor een afzonderlijk scenario. De klasse- en methodenaam beschrijven **samen** het verwachte gedrag.

### Namen en plaatsing

De projectnamen volgen `Planning.<onderdeel>.Tests`. Testbestanden en testklassen gebruiken doorgaans de bestaande `Should`-vorm: [`StepPlanShould.cs`](../tests/Planning.Domain.Tests/PlannedActivities/StepPlanShould.cs) bevat `StepPlanShould` met `AddStepsInOrderWithoutDuplicateSortOrders`; [`CreateActivityShould.cs`](../tests/Planning.Services.Tests/PlannedActivities/CreateActivityShould.cs) bevat `CreateActivityShould` met `RejectAnotherUsersTimeBlockWithoutSavingAnActivity`. Methoden zijn beschrijvende Engelse PascalCase-zinnen. Dit legt de bestaande conventie vast en schrijft geen nieuw verplicht naampatroon voor.

Plaats tests onder `tests/<testproject>/`, gegroepeerd naar functionaliteit of functioneel concept zoals `PlannedActivities`, `DayPlanning`, `Identity` of `Migrations`. Een directory hoeft de productiecode niet blindelings te spiegelen. **Bekijk vóór het maken van een nieuw testbestand of een nieuwe directory of het scenario al een geschikte plek heeft.** Zet verwante tests op een logische plek bij elkaar, bijvoorbeeld normale, alternatieve en foutscenario's; alfabetische volgorde is niet verplicht en nieuwe tests komen niet automatisch onderaan.

Splits wanneer verschillende verantwoordelijkheden, sterk uiteenlopende setup, moeilijke vindbaarheid of diagnose een bestand minder begrijpelijk maken. Vermijd zowel onnodige fragmentatie als moeilijk onderhoudbare, omvangrijke bestanden. Er is geen vaste grens in regels of testaantal. Een nieuwe directory of abstractie vraagt organisatorische meerwaarde.

### Testdata, fixtures en afhankelijkheden

Houd de relevante setup zichtbaar. Gebruik een helper, fixture, builder of factory wanneer die herhaling of bijkomstige complexiteit vermindert zonder de essentie te verbergen. De huidige suite heeft onder meer [`Fixtures`](../tests/Planning.Services.Tests/Fixtures/), een gerichte [`DayPlanningTestData`](../tests/Planning.Client.Tests/Pages/DayPlanning/DayPlanningTestData.cs), recording services en fakes. Er geldt geen verplicht builder- of factorypatroon.

Gedeelde testinfrastructuur, zoals een PostgreSQL-container of testserver, is toegestaan. **Tests mogen niet afhankelijk zijn van onbedoeld gedeelde veranderlijke testtoestand, achtergebleven data of uitvoervolgorde.** Zorg per test voor een voorspelbare begintoestand en isoleer relevante records en service-instanties waar nodig. Unieke gebruikers-ID's of activiteitnamen helpen, maar garanderen op zichzelf geen volledige isolatie. Er geldt voorlopig geen nieuw verplicht database-resetmechanisme. Beheers datum, tijd, tijdzone en externe timing wanneer ze de uitkomst beïnvloeden.

Gebruik echte PostgreSQL als queries, opslag, relaties, transacties of constraints het testdoel zijn. Gebruik de echte HTTP-pipeline voor servercontract en middleware; een nagebootste HTTP-handler is geschikt voor gericht API-clientgedrag. Vervang services of authenticatie alleen als hun werking bewust buiten scope valt. Gebruik een echte browser waar browsermechanismen, JavaScript of de volledige interactie essentieel zijn. Externe services mogen gecontroleerd worden vervangen, met realistische integratievalidatie wanneer hun grens relevant is. Een test double levert geen bewijs voor de vervangen integratie.

## Uitvoering en verslaglegging

| Moment | Afspraak |
|---|---|
| Tijdens implementatie | Kies gerichte relevante tests voor snelle feedback. Een projectbestand en xUnit-filter kunnen de uitvoering beperken. |
| Na een samenhangende wijziging | Voer de volledige niet-E2E-suite uit voor bredere regressiecontrole. |
| Vóór merge of afronding van een user story | Voer relevante E2E-tests uit; bij bredere of risicovolle wijzigingen de volledige E2E-suite. |

Vanuit de repositoryroot zijn dit de bestaande commando's:

```bash
dotnet test Planning.sln --filter 'FullyQualifiedName!~Planning.E2E.Tests'
dotnet test tests/Planning.E2E.Tests/Planning.E2E.Tests.csproj --settings playwright.chrome.runsettings
```

Voor containerafhankelijke tests moet Docker draaien; de E2E-suite gebruikt Google Chrome, een tijdelijke database en een eigen server. De applicatie hoeft daarvoor niet apart te draaien. Zie de [README](../README.md#development--testing) voor de actuele lokale instructies. Streef naar reproduceerbare resultaten onder gelijkwaardige lokale en toekomstige CI-omstandigheden. Meet uitvoerkosten vóór optimalisatie; er zijn nog geen gemeten looptijden of stabiliteitscijfers en dus geen harde tijdslimieten.

### AI-ondersteunde testuitvoering

- **Uitvoering:** de developer voert standaard tests uit. Een AI-agent voert tests uitsluitend uit op verzoek of met expliciete toestemming van de developer en noemt de relevante tests of groepen.
- **Falen:** de developer kan resultaten en foutmeldingen aanleveren. Zet autonome test- en correctiecycli alleen doelgericht in wanneer hun meerwaarde opweegt tegen het AI-verbruik.
- **Verslaglegging:** rapporteer afzonderlijk welke controles geslaagd, gefaald of niet uitgevoerd zijn en welke relevante controle ontbreekt, voor zover bekend. Een niet-uitgevoerde test is niet geslaagd.
- **Beoordeling:** een paar groene tests volstaan niet automatisch voor validatie van een user story. Pas verwachte resultaten niet alleen aan om een falende test groen te krijgen. De developer beoordeelt de uitkomst.

## Toekomstige aandachtspunten

De volgende punten zijn **geen opdracht om nu infrastructuur, tests of CI te bouwen**. We introduceren geen tests, testinfrastructuur of abstracties uitsluitend voor hypothetische toekomstige functionaliteiten.

- **CI:** als CI wordt ingevoerd, is de richting een build, statische controles en volledige niet-E2E-suite per pull request, relevante E2E-validatie vóór merge, en de volledige suite periodiek of vóór release. Als de volledige suite voldoende snel en betrouwbaar blijkt, kan die bij iedere pull request draaien. De pipelineconfiguratie staat nog open.
- **Herziening:** evalueer tijdens de voorbereiding van een wezenlijk nieuwe grens, technologie of risicocategorie of deze strategie volstaat. Bij de eerste offline feature: verduidelijk requirements en architectuur, analyseer risico's en pas zo nodig richtlijnen en AI-skills aan vóór implementatie. Herhaal dat bij nieuwe relevante grenzen, zoals synchronisatie. Herzie ook bij ontsnappende defecten, stijgende onderhoudskosten, een trage of instabiele suite of werkelijk productiegebruik. Er geldt geen vaste kalenderfrequentie. Een afzonderlijke backlogtaak voor evaluatie bij offline functionaliteit is passend zodra de scope concreet is.
- **Afwijkingen:** motiveer betekenisvolle afwijkingen met de afspraak, reden en gevolgen voor dekking, risico en onderhoud. Een AI-agent mag een afwijking voorstellen; de developer beslist over wijzigingen aan de geldende strategie.

**Offline roadmap (voorwaardelijke testbehoeften):**

| Fase | Aanvullende risico's en mogelijk bewijs |
|---|---|
| 0 — online MVP | Huidige strategie; geen specifieke offline tests. |
| 1 — offline raadplegen | Opstarten, lokale gegevensbeschikbaarheid, relevant cachegedrag en begrijpelijke offline status. |
| 2 — offline uitvoeren | Duurzame lokale opslag van voortgang, synchronisatie, retries, dubbele verwerking en herstel. |
| 3 — offline plannen | Offline CRUD en verplaatsen, conflicten, volgorde en gegevensconsistentie. |
| 4 — uitgebreid beheer | Behoeften bepalen zodra de scope concreet is. |

Afhankelijk van de gekozen architectuur kunnen units voor sync- en conflictregels, integratie met echte lokale opslag, API-tests voor herhaalde requests, componenttests voor status, browsertests voor browseropslag, netwerkonderbreking en service workers indien gebruikt, en E2E-tests voor kritieke offline reizen passend worden. Dit legt geen offline architectuur, browsermatrix of verplichte testlijst vast.

De systematische beoordeling en eventuele reorganisatie van bestaande tests volgt in een afzonderlijke taak. Afstemming van AI-skills en repository-instructies volgt in PL-138.

## Bronnen

Deze richtlijn verwerkt de goedgekeurde projectspecifieke besluiten van PL-136 en de geverifieerde repositoryconventies. De onderstaande bronnen geven achtergrond; zij zijn geen extra projectregels.

- [ISTQB Glossary](https://glossary.istqb.org/) — begrippen en testtechnieken.
- [The Practical Test Pyramid](https://martinfowler.com/articles/practical-test-pyramid.html) en [On the Diverse And Fantastical Shapes of Testing](https://martinfowler.com/articles/2021-test-shapes.html) — testgranulariteit en contextafhankelijke verdeling.
- [The Testing Trophy and Testing Classifications](https://kentcdodds.com/blog/the-testing-trophy-and-testing-classifications) — inspiratie voor integratiegerichte afwegingen.
- [Microsoft: Unit testing best practices](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-best-practices) — leesbaarheid, assertions en onderhoudbaarheid.
- [Microsoft: Integration tests in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests) en [Test Razor components in Blazor](https://learn.microsoft.com/en-us/aspnet/core/blazor/test) — HTTP- en componentgrenzen.
- [Martin Fowler: Test Double](https://martinfowler.com/bliki/TestDouble.html) — doelgericht vervangen van afhankelijkheden.
