# RAPORT · Proiect individual

**Student:** Lazar Amalia-Maria
**Intrebarea (nr. 2):** De la cate evaluari recomandarile personale bat regula "cele mai populare"?
**Masura:** precizie@5

## 1. Datele

`book-ratings.csv`: 6599 evaluari, 300 de cititori, 39 de carti, note de la 1 la 5. Fiecare cititor are intre 18 si 26 de evaluari.

## 2. Metoda (proiectul `Biblioteca.Experiment`)

Pentru ca toti cititorii din fisier au cel putin 18 evaluari, simulez cititori noi:

- 20% dintre cititori (60) devin **cititori de test**; ceilalti 240 raman cu toate evaluarile.
- Pentru fiecare cititor de test ascund **8 evaluari** (setul de test, acelasi pentru toate experimentele).
- Din evaluarile ramase ii dau modelului doar primele **k** evaluari, cu k = 1, 2, 3, 5, 8, 10.
- Pentru fiecare k reantrenez **MatrixFactorization** cu aceleasi optiuni ca in aplicatie (rank 16, 20 de iteratii).
- Compar top 5 MF cu top 5 **R1** (cartile cu cele mai multe evaluari, fara cele deja evaluate de cititor).
- O carte recomandata e **corecta** daca e printre cele 8 ascunse si cititorul i-a dat nota >= 4.
- **precizie@5** = carti corecte / 5, mediata pe cei 60 de cititori de test.

## 3. Configuratiile

| Configuratia | Descriere |
|---|---|
| **C1** (referinta) | Regula R1 pentru toti cititorii |
| **C2** | MatrixFactorization daca cititorul are >= 5 evaluari, altfel R1 |
| **C3** | MatrixFactorization daca cititorul are >= 2 evaluari, altfel R1 |

Configuratiile difera printr-un singur aspect: **pragul** de la care se folosesc recomandarile personale.

## 4. Rezultate

### 4.1 Precizie@5 in functie de numarul de evaluari cunoscute (k)

| k (evaluari cunoscute) | R1 (populare) | MF | Castiga |
|---|---|---|---|
| 1 | 0,057 | 0,133 | MF |
| 2 | 0,050 | 0,173 | MF |
| 3 | 0,030 | 0,190 | MF |
| 5 | 0,040 | 0,257 | MF |
| 8 | 0,050 | 0,300 | MF |
| 10 | 0,067 | 0,353 | MF |

Programul afiseaza: "MF bate R1 incepand de la k = 1 evaluari (si pentru toate valorile mai mari)".
Timp de antrenare MF: 8-17 ms (prima rulare 266 ms, din cauza incarcarii ML.NET).

### 4.2 Cele 3 configuratii (media pe toate valorile k)

| Configuratia | precizie@5 |
|---|---|
| C1: R1 pentru toti | 0,049 |
| C2: MF de la 5 evaluari | 0,174 |
| C3: MF de la 2 evaluari | **0,222** |

## 5. Concluzia

Castiga **C3** (MF de la 2 evaluari), cu precizie@5 = **0,222**, de aproximativ 4,5 ori mai mult decat referinta C1 (0,049) si mai mult decat C2 (0,174).

Raspunsul la intrebare: pe aceste date, recomandarile personale bat regula "cele mai populare" **de la prima evaluare** (k = 1: 0,133 fata de 0,057), iar diferenta creste cu fiecare evaluare in plus (k = 10: 0,353 fata de 0,067). C2 pierde pentru ca tine cititorii cu 1-4 evaluari pe R1, desi pentru ei MF era deja mai bun.

De ce R1 e atat de slaba: recomanda aceleasi carti tuturor, iar "popular" nu inseamna "apreciat". Cartea cu cele mai multe evaluari, Amintiri din copilarie, are media doar 2,79. MF foloseste gusturile cititorilor asemanatori, deci invata ceva util chiar din 1-2 note.

Aleg C3, cu pragul 2, si nu un prag mai mic: cu o singura evaluare MF castiga deja in medie, dar recomandarea se bazeaza pe o singura nota, deci e mai putin stabila. Pragul 2 e configuratia castigatoare dintre cele testate.

Limite: datele sunt sintetice; setul de test are doar 8 evaluari pe cititor, deci precizia absoluta e mica; pentru k = 0 (cititor fara evaluari) MF nu poate recomanda si ramane R1.

## 6. Implementarea in aplicatie

- `RecommendationService.MfThreshold` = pragul castigator.
- `RecommendWithThresholdAsync`: cititor cu >= prag evaluari -> MatrixFactorization; altfel -> R1 (cele mai populare).
- Endpoint-ul `GET /api/v2/readers/{id}/recommendations` foloseste pragul si raspunsul spune metoda (`method`), numarul de evaluari ale cititorului (`ratings`), pragul (`threshold`) si motivul (`reason`).

Exemple (din `Misiunea1.http`):
- cititorul 5 (23 de evaluari) -> `"method": "MatrixFactorization"`, `"reason": "Cititorul are 23 evaluari (>= pragul de 2): recomandari personale."`
- cititorul 999 (0 evaluari) -> `"method": "R1 (cele mai populare)"`, `"reason": "Cititorul are 0 evaluari (sub pragul de 2): cele mai populare carti."`
