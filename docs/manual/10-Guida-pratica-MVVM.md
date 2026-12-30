# Guida pratica MVVM - dal Model alla View

**PasseroFramework-NT 0.31.0 — Esercitazioni in italiano**

Questa guida è per chi conosce le basi di C# e vuole realizzare un gestionale senza dover prima studiare tutte le classi del framework. Costruiremo mentalmente un'anagrafica clienti, la proveremo senza interfaccia grafica e poi vedremo come si collega a una vera maschera. Infine passeremo a una testata ordine con le sue righe.

Gli esempi si riferiscono alla versione 0.31.0 dopo F21.3.2. I programmi completi da eseguire sono quelli del repository, già utilizzati dalla CI. I frammenti di adattamento alla propria applicazione indicano esplicitamente le parti da completare: non sono nuovi progetti verificati.

## Le tre parti di un'applicazione

Immaginiamo una scheda cliente con codice, nome e città. Vogliamo poter cercare un cliente, modificarlo, aggiungerne uno o eliminarlo.

- **Model:** descrive che cosa è un cliente, quali dati contiene e quali regole devono rispettare.
- **ViewModel:** gestisce i clienti che abbiamo caricato, quello corrente, le modifiche, la validazione e i comandi.
- **View:** è la maschera che l'utente vede: caselle di testo, griglia, pulsanti e messaggi.
- **Repository:** legge e scrive i dati nel database. Il ViewModel gli chiede di farlo; la View non esegue SQL.

```text
Utente
   |
   v
View (form, griglia, DataNavigator)
   | binding e comandi
   v
ViewModel<Customer> ----> Repository<Customer> ----> Database
   |
   v
Model Customer (proprieta e regole)
```

Per esempio, premendo Save, la View chiede al ViewModel di salvare il cliente corrente. Il ViewModel controlla i dati e usa il repository. Solo dopo un salvataggio confermato rende disponibili i nuovi dati. Non serve scrivere un INSERT o un UPDATE nel pulsante.

La separazione ha un vantaggio concreto: possiamo mantenere Model e ViewModel passando da una maschera WinForms-NT a una maschera Wisej.NET, oppure da Dapper a Entity Framework Core. Non significa che le due View siano lo stesso controllo grafico.

## Lezione 1 - Preparare il progetto

Serve il .NET SDK 10. Scegli un solo riferimento Passero per il progetto che lo usa.

| Applicazione | Package NuGet |
| --- | --- |
| Console, servizio, libreria senza UI | Passero.Framework.NT |
| Applicazione web con Wisej.NET 4.1 | Passero.Framework.NT.Wisej |
| Applicazione WinForms-NT | Passero.Framework.NT.WinFormsNT |

Tutte e tre le distribuzioni contengono Core, Dapper, EF Core, Hybrid, DI e l'analyzer dei metadata. Le edizioni UI aggiungono i rispettivi controlli. Non installare anche i vecchi package modulari.

Esempio per una console:

```xml
<ItemGroup>
  <PackageReference Include="Passero.Framework.NT" Version="0.31.0" />
</ItemGroup>
```

I package 0.31.0 vengono prodotti in CI e non si presume che siano pubblicati su NuGet.org. Dal repository puoi generarli in un feed locale:

```sh
python3 scripts/pack-distributions.py artifacts/packages
python3 scripts/verify-packages.py artifacts/packages 0.31.0
```

Configura il restore del tuo progetto con quel feed e le sorgenti delle dipendenze esterne; usa le istruzioni della [guida di consolidamento](../F21.3.2-NuGet-consolidation.md) per impedire che la cache recuperi i vecchi adapter con lo stesso numero di versione.

Il percorso più semplice per imparare è partire dai programmi già presenti, senza creare da zero un progetto:

```sh
dotnet run --project samples/Passero.Framework.NT.Sample
dotnet run --project samples/Passero.Framework.NT.Sample -- --ef
```

Esegui i comandi dalla radice del repository. Il primo usa Dapper, il secondo EF Core. Il programma crea un database SQLite temporaneo e lo elimina al termine. Non usa i database di lavoro.

## Lezione 2 - Scrivere il Model

Un Model è normalmente una semplice classe C#. Non serve derivare da una classe di form o dal DbContext. Questo è il Model Customer del [sample reale](../../samples/Passero.Framework.NT.Sample/Customer.cs):

```csharp
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Passero.Framework.NT;

[GenerateEntityMetadata]
[Table("PASSERO_CUSTOMERS")]
public sealed class Customer
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None), Column("ID")]
    public int Id { get; set; }

    [Required, MaxLength(120), Column("DISPLAY_NAME")]
    public string Name { get; set; } = "";

    [MaxLength(100), Column("CITY")]
    public string? City { get; set; }
}
```

| Elemento | Significato pratico |
| --- | --- |
| Table | Nome della tabella nel database. |
| Key | Identifica in modo univoco ogni riga. |
| DatabaseGenerated(None) | Il codice Id è assegnato dall'applicazione, non dal database. |
| Column | Nome della colonna fisica; può essere diverso dalla proprietà C#. |
| Required | Il nome non può essere vuoto. |
| MaxLength | Lunghezza massima del testo. |
| string? | La città può essere assente (null). |
| GenerateEntityMetadata | Chiede al generatore di codice di preparare i metadata della classe durante la compilazione. |

Il nome C# è Name; nel database è DISPLAY_NAME; sulla maschera può essere "Ragione sociale". Sono tre nomi con tre scopi diversi. Nei binding e nei criteri Passero usiamo `nameof(Customer.Name)`, non DISPLAY_NAME.

La tabella deve esistere. Le annotazioni non fanno una migrazione automatica a ogni Save. Come esempio per SQLite, la struttura logica corrisponde a:

```sql
CREATE TABLE PASSERO_CUSTOMERS (
    ID INTEGER PRIMARY KEY,
    DISPLAY_NAME TEXT NOT NULL,
    CITY TEXT NULL
);
```

Il sample, invece di usare questo script, crea lo schema con EF Core EnsureCreatedAsync su un file nuovo. Non usarlo per aggiornare un database già in produzione. Mantieni i vincoli del database coerenti con il Model; SQLite non impone da solo tutte le lunghezze delle stringhe.

### Prova da fare

Aggiungi alla classe una proprietà Email facoltativa con MaxLength. In un database reale dovrai anche aggiungere la relativa colonna con una migrazione. Non devi riscrivere il ViewModel soltanto perché il Model contiene un campo in più.

### Chiavi generate e campi calcolati

Se il database assegna il codice, usa una chiave e DatabaseGenerated(Identity) con un tipo supportato e uno schema coerente. Non assegnare a mano il codice generato; attendi il Save. Un campo calcolato dal database si dichiara con DatabaseGenerated(Computed); un campo solo applicativo, che non ha una colonna, con NotMapped. Non sono sinonimi. Per i tipi di concorrenza e le chiavi composte, vedi [Model e persistenza](02-Models-and-persistence.md).

## Lezione 3 - Creare il ViewModel

Un ViewModel sa gestire qualunque Model per il quale esista un repository. Se il nostro cliente ha solo esigenze CRUD ordinarie, non serve creare una nuova classe ViewModel.

Nel `Program.cs` del sample trovi questa preparazione. Il percorso `path` è quello del database temporaneo appena creato dal programma; `engine` è scelto dagli argomenti della riga di comando.

```csharp
using Passero.Framework.NT;
using Passero.Framework.NT.Dapper;
using Passero.Framework.NT.EntityFramework;

// Dopo aver predisposto il database:
var options = new DatabaseOptions(
    DatabaseProvider.Sqlite, $"Data Source={path};Pooling=False");

IRepositoryFactory factory = engine == OrmEngine.Dapper
    ? new DapperRepositoryFactory(options)
    : new EfRepositoryFactory(options);

await using var vm = new ViewModel<Customer>(factory.Create<Customer>());
await vm.LoadAsync();
```

Qui abbiamo scelto il motore nel punto in cui inizializziamo l'applicazione, non dentro la form. Per un progetto vero, leggi la stringa di connessione dalla configurazione protetta.

Le informazioni principali del ViewModel:

| Proprietà | A cosa serve |
| --- | --- |
| ModelItem | Il cliente che stiamo visualizzando o modificando. |
| ModelItemShadow | Copia dei valori precedenti, confermati dal database; null durante un nuovo inserimento. |
| ModelItems | Copie dei record confermati caricati dalla query. |
| Count | Quanti record sono caricati (non il totale dell'intera tabella). |
| Position | Posizione corrente, da zero; -1 se non c'è una riga selezionata o durante New. |
| IsDirty | Ci sono modifiche da risolvere. |
| HasErrors | Il Model corrente presenta errori di validazione. |
| LastOutcome | Esito effettivo dell'ultima operazione. |

Non modificare direttamente ModelItems o ModelItemShadow. Per scrivere i dati usa ModelItem e i comandi. La lista è la fotografia dei record caricati; il singolo ModelItem è il foglio di lavoro.

## Lezione 4 - New, Save, Edit, Undo, Delete

Ora lavoriamo sul database temporaneo vuoto del sample. I frammenti di questa lezione sono sequenziali e assumono che l'operazione precedente sia riuscita. Non rilanciarli contro un database contenente già Id = 1.

### Inserire un cliente

```csharp
vm.AddNew();
vm.ModelItem!.Id = 1;
vm.ModelItem.Name = "Ada Rossi";
vm.ModelItem.City = "Teramo";
vm.NotifyEdited();

await vm.SaveAsync();
Console.WriteLine(vm.LastOutcome);
```

AddNew prepara una nuova istanza. Non inserisce ancora nulla nel database. NotifyEdited informa il ViewModel che abbiamo modificato le proprietà, anche se il Model non implementa notifiche proprie. SaveAsync valida e delega l'inserimento al repository. L'esito atteso è OperationOutcome.Committed; verificalo prima di continuare.

### Modificare senza ancora salvare

```csharp
vm.BeginEdit();
vm.ModelItem!.City = "Pescara";
vm.NotifyEdited();

Console.WriteLine(vm.ModelItem.City);        // Pescara
Console.WriteLine(vm.ModelItemShadow!.City);  // Teramo
```

Il database contiene ancora Teramo. Se vogliamo rinunciare:

```csharp
vm.Undo();
Console.WriteLine(vm.ModelItem!.City); // Teramo
```

Undo annulla le modifiche locali: non esegue un UPDATE al contrario. Dopo un Save confermato non è un modo per ripristinare il vecchio database.

### Salvare una modifica

```csharp
vm.BeginEdit();
vm.ModelItem!.City = "Ascoli Piceno";
vm.NotifyEdited();
await vm.SaveAsync();
Console.WriteLine(vm.LastOutcome); // Committed se riuscito
```

Il record corrente e la sua copia confermata ora contengono Ascoli Piceno se il salvataggio è riuscito. In una maschera la griglia si aggiorna senza che sia necessario manipolarne direttamente le righe.

### Validare

Dopo un precedente Save riuscito, proviamo un nome vuoto:

```csharp
vm.BeginEdit();
vm.ModelItem!.Name = "";
vm.NotifyEdited();
vm.ValidateCurrent();
Console.WriteLine(vm.HasErrors); // True
vm.Undo();
```

Il problema è definito dal Required del Model. La UI deve presentare il messaggio all'utente, non duplicare ogni regola del Model.

### Navigare ed eliminare

Su più righe pulite, caricate con un ordinamento stabile, possiamo invocare MoveFirst, MoveNext, MovePrevious e MoveLast, verificando prima CanExecute con il corrispondente ViewModelCommand. Le posizioni si riferiscono ai record attualmente caricati. Non si può cambiare record perdendo modifiche non risolte.

```csharp
if (vm.CanExecute(ViewModelCommand.Next))
    vm.MoveNext();
```

Per eliminare il cliente di prova, con riga corrente pulita e autorizzata, chiedi conferma nella View prima di chiamare:

```csharp
if (vm.CanExecute(ViewModelCommand.Delete))
    await vm.DeleteAsync();
```

Non eseguire questa prova su dati reali. Delete è una operazione persistente, non un Undo.

### Esercizio verificabile

Esegui il [walkthrough completo](../../samples/Passero.Framework.NT.Walkthrough/Program.cs):

```sh
dotnet run --project samples/Passero.Framework.NT.Walkthrough -c Release
dotnet run --project samples/Passero.Framework.NT.Walkthrough -c Release -- --ef
```

Il programma verifica con asserzioni: nuovo buffer vuoto, campo obbligatorio, commit, undo, update, batch, ricerca e cancellazione. Cerca il messaggio PASS F21.3 walkthrough. A differenza dei frammenti esemplificativi sopra, questo è il programma eseguibile già presente nel repository e nella CI.

## Lezione 5 - Scrivere un ViewModel specializzato

Quando l'applicazione ha una funzione specifica, ad esempio "carica solo i clienti di una città", possiamo creare una classe derivata. La seguente è una piccola variante didattica dello schema usato da SalesMasterViewModel in [DemoEditors.cs](../../samples/Passero.Framework.NT.PasseroDemo/DemoEditors.cs).

```csharp
using Passero.Framework.NT;

public sealed class CustomerViewModel(IPasseroRepository<Customer> repository)
    : ViewModel<Customer>(repository)
{
    public Task LoadByCityAsync(string city, CancellationToken ct = default)
    {
        return LoadAsync(
            new QuerySpec(Filters: [new(nameof(Customer.City), city)]), ct);
    }
}
```

Il costruttore riceve il repository tipizzato. Non contiene una connessione e non sa se useremo Wisej o WinForms-NT. Il metodo usa il nome C# City e un filtro di uguaglianza, non concatena SQL.

Al posto del precedente ViewModel generico:

```csharp
await using var vm = new CustomerViewModel(factory.Create<Customer>());
await vm.LoadByCityAsync("Teramo");
```

Questa è una nuova istanza, da usare in una propria sessione di editing; non sostituire un editor sporco. ReloadAsync conserva la query attuale; `LoadAsync(new QuerySpec())` torna all'insieme senza quei filtri, fermo restando lo scope autorizzato del repository.

### La sessione

In un gestionale è conveniente avere una PasseroSession con il contesto utente e la factory. La sessione tiene traccia degli editor creati e ne coordina la durata.

```csharp
await using var session = new PasseroSession(new(Guid.NewGuid()), factory);
var vm = session.CreateViewModel<Customer, CustomerViewModel>(r => new(r));
await vm.LoadByCityAsync("Teramo");
```

È un frammento di composizione da usare in alternativa a quello precedente, non in aggiunta. Il Guid dell'esempio è un identificatore didattico, non un'identità autenticata. In un'applicazione multiutente, usa identità e autorizzazione server-side reali. Quando la sessione crea il ViewModel, è la sessione a gestirne la durata.

## Lezione 6 - Disegnare la View

Usiamo il designer della piattaforma scelta. Per Wisej.NET servono i controlli Wisej.Web; per WinForms-NT i controlli System.Windows.Forms forniti da WinForms-NT. Il Model e il ViewModel rimangono nel progetto applicativo condiviso.

Una View per l'anagrafica potrebbe essere:

```text
+---------------------------------------------------------+
| First  Previous  Next  Last  New  Save  Undo  Delete   |
+---------------------------------------------------------+
| Codice     Nome                        Citta           |
| 1          Ada Rossi                   Teramo          |
| 2          Bruno Bianchi               Pescara         |
+---------------------------------------------------------+
| Codice [ txtId      ]                                   |
| Nome   [ txtName                     ]                  |
| Citta  [ txtCity                     ]                  |
| errorLabel / statusLabel                               |
+---------------------------------------------------------+
```

Nel designer inserisci:

| Componente | Name suggerito | Funzione |
| --- | --- | --- |
| BindingSource | editSource | Sorgente per le caselle del cliente corrente. |
| BindingSource | rowsSource | Sorgente per la griglia dei record confermati. |
| DataGridView | grid | Elenco in sola lettura. |
| TextBox | txtId, txtName, txtCity | Campi da modificare. |
| Label | errorLabel, statusLabel | Errori e stato. |
| DataNavigatorBar | navigatorBar | Una toolbar per i comandi CRUD. |

Imposta i due BindingSource sul tipo Customer a design-time, se supportato dal designer. Imposta ReadOnly sulla griglia, disabilita inserimento/eliminazione diretta e crea le colonne con DataPropertyName Id, Name e City. Non abilitare ordinamenti locali delle righe; ordina tramite la query del ViewModel.

Conserva i file fisici CustomerForm.cs, CustomerForm.Designer.cs e le risorse eventualmente generate dalla piattaforma. Il costruttore senza parametri esegue soltanto InitializeComponent; la connessione e il caricamento devono avvenire a runtime.

```csharp
public partial class CustomerForm : Form
{
    public CustomerForm()
    {
        InitializeComponent();
    }
}
```

Non incollare codice SQL o di apertura della sessione in InitializeComponent. Non modificare manualmente i file gestiti dal designer. I designer visuali richiedono l'ambiente e l'estensione corretti: la compilazione del progetto non dimostra che un designer si apra correttamente.

## Lezione 7 - Collegare View, ViewModel e DataNavigator

Per imparare il binding in una maschera completa, usiamo la schermata Publishers già presente in PasseroDemo, identica come logica nelle due piattaforme. Publisher è un altro Model, con codice pub_id e ragione sociale pub_name. Puoi poi applicare la stessa ricetta a Customer.

### La maschera reale, in pochi passaggi

Avvia la demo WinForms-NT:

```sh
dotnet run --project samples/Passero.Framework.NT.PasseroDemo.WinFormsNT
```

Oppure la demo Wisej:

```sh
dotnet run --project samples/Passero.Framework.NT.PasseroDemo.Wisej
```

Per Wisej apri http://127.0.0.1:5190/Default.html. Dal launcher scegli Publishers. La demo inizializza una propria copia temporanea dei dati. Per cambiare ORM in WinForms-NT aggiungi `-- --ef`; in Wisej imposta PASSERO_DEMO_ORM=EF nell'ambiente prima di avviare. Hybrid è disponibile con `-- --hybrid` o PASSERO_DEMO_ORM=Hybrid.

Apri questi sorgenti nelle rispettive piattaforme:

- [WinForms-NT PublisherForm.cs](../../samples/Passero.Framework.NT.PasseroDemo.WinFormsNT/PublisherForm.cs) e [Designer](../../samples/Passero.Framework.NT.PasseroDemo.WinFormsNT/PublisherForm.Designer.cs).
- [Wisej PublisherForm.cs](../../samples/Passero.Framework.NT.PasseroDemo.Wisej/PublisherForm.cs) e [Designer](../../samples/Passero.Framework.NT.PasseroDemo.Wisej/PublisherForm.Designer.cs).
- [Models.cs](../../samples/Passero.Framework.NT.PasseroDemo/Models.cs): il Model Publisher.
- [DemoEditors.cs](../../samples/Passero.Framework.NT.PasseroDemo/DemoEditors.cs): creazione dei ViewModel.
- [CrudPage.cs](../../samples/Shared.PasseroDemo.UI/CrudPage.cs): collegamento fra form, navigator e ViewModel.

Lo stesso CrudPage è condiviso dai due host e compilato con il namespace di ciascuna piattaforma. È un helper interno della demo (non una classe pubblica da cercare nel package).

### Il cuore del collegamento

Questo è un estratto semplificato, adattato a Customer, della configurazione runtime di CrudPage. Assume che il designer abbia già creato i controlli sopra e che il codice della form abbia ricevuto un ViewModel dalla sessione.

Importa Passero.Framework.NT e, nella View WinForms-NT, Passero.Framework.NT.WinFormsNT e System.Windows.Forms; nella View Wisej, Passero.Framework.NT.Wisej e Wisej.Web.

```csharp
var nav = navigatorBar.Navigator;
var validation = new ValidationAdapter<Customer>(vm);
validation.BindSummary(message => errorLabel.Text = message);

var entry = nav.AddValidatedViewModel(
    vm, editSource, validation, "Customers", "editor");

if (!nav.SetActiveViewModel(vm))
    throw new InvalidOperationException("Cannot activate editor.");

var rows = new CommittedRowsBinding<Customer>(vm, rowsSource);
grid.DataSource = rowsSource;

txtName.DataBindings.Add(
    "Text", editSource, nameof(Customer.Name), true,
    DataSourceUpdateMode.OnPropertyChanged);

txtCity.DataBindings.Add(
    "Text", editSource, nameof(Customer.City), true,
    DataSourceUpdateMode.OnPropertyChanged);

await vm.LoadAsync();
```

AddValidatedViewModel crea e gestisce internamente l'adapter del buffer corrente; non creare un secondo BindingAdapter sullo stesso editSource. CommittedRowsBinding, invece, mantiene le copie confermate per la griglia. DataNavigatorBar contiene i pulsanti standard: il codice non deve riscrivere il salvataggio nel Click.

Questo estratto mostra il collegamento centrale, non l'intera maschera. In un'applicazione completa conserva nav, validation, entry e rows con la durata della form; collega i campi e gli eventi di seguito prima di abilitare l'editor; controlla l'esito del Load e gestisci gli errori. La demo fornisce già il ciclo di vita completo.

### Perché due BindingSource?

Se il cliente corrente è Ada e premi New, ModelItem diventa una nuova istanza vuota, mentre i record confermati nella griglia non cambiano. Se entrambi i controlli condividono la stessa sorgente, rischi di rivedere Ada nella form New o di mostrare cambiamenti non ancora salvati nella lista.

| Azione | Caselle di testo (editSource) | Griglia (rowsSource) |
| --- | --- | --- |
| Seleziona Ada | Valori di Ada | Record confermati |
| New | Nuovo buffer: testo vuoto, numeri ai default | Invariata |
| Scrivi un nome | Nome appena digitato | Invariata |
| Save riuscito | Valori confermati dal DB | Riga inserita o aggiornata |
| Undo prima del Save | Valori ripristinati o nuovo scartato | Invariata |

### Input, conversioni e selezione

Con i binding nativi occorre segnalare l'input dell'utente al navigator. In un evento TextChanged, verifica che la form sia pronta, che la modifica venga dall'utente, che l'editor sia abilitato e che il navigator non sia occupato; poi chiama:

```csharp
nav.MarkEditorPending(entry);
```

Non contrassegnare come input dell'utente i cambiamenti provocati da Load, Undo o navigazione. Per un numero come Id, gestisci le conversioni attraverso il binding nativo e ValidationAdapter: un testo non numerico non deve arrivare al database e non deve consentire un cambio riga che nasconda l'errore. Vedi la gestione dei campi numerici in [MasterDetailPage.cs](../../samples/Shared.PasseroDemo.UI/MasterDetailPage.cs). Se vuoi leggere direttamente i valori dai controlli, esiste anche DirectBindingAdapter con BindValidated; [UI e binding](05-UI-and-binding.md) mostra tale alternativa.

Per selezionare un cliente dalla griglia, inoltra l'indice e la revisione mostrata, non direttamente la Position del BindingSource. Nell'evento CellDoubleClick, dopo aver verificato form pronta e indice valido:

```csharp
await nav.SelectPositionAsync(entry, e.RowIndex, rows.Revision);
```

L'indice ha senso solo nella lista e revisione cui appartiene. Se differisci l'evento, conserva la revisione originale. Il navigator rifiuta la navigazione quando ci sono modifiche da risolvere.

### Stato e chiusura

Collega gli eventi StateChanged e Error per aggiornare i controlli e lo stato. Disabilita i campi mentre la ViewModel è busy, non ha una riga, è in sola lettura oppure non ha autorizzazione alla scrittura. Il fatto che il pulsante sia disabilitato non è una misura di sicurezza del database.

Quando si chiude la form, occorre evitare di perdere modifiche e attendere eventuali operazioni in corso. Scollega i binding dei TextBox, la griglia e gli eventi prima di rilasciare il DataNavigatorBar/navigator; poi rilascia gli adapter, i BindingSource e la sessione posseduti dalla form. Non disporre risorse prese in prestito. Il navigator non chiude il ViewModel per conto dell'applicazione. Leggi il Dispose di CrudPage e ShutdownAsync di PublisherForm: sono la ricetta completa, anche per la chiusura avviata dalla barra del titolo.

### Esercizio sulla demo

1. Apri Publishers e seleziona un record.
2. Premi New: le caselle sono vuote, la griglia non cambia.
3. Prova a salvare senza un codice obbligatorio: non deve apparire una nuova riga.
4. Inserisci un codice nuovo (massimo 4 caratteri) e un nome, poi Save.
5. Cambia la città e premi Undo: il vecchio valore ritorna.
6. Cambia di nuovo, salva, usa Refresh e verifica i dati confermati.
7. Elimina soltanto il record di prova.

Il codice della demo esercita anche questi passaggi mediante smoke test. Puoi eseguire WinForms-NT senza finestra con `-- --smoke`. I test runtime non certificano la modifica visuale nel designer.

## Lezione 8 - Cercare i dati

Un filtro si scrive con la proprietà C#, un valore e, se necessario, un operatore. Il repository usa parametri e il dialetto appropriato.

```csharp
await vm.LoadAsync(new QuerySpec(
    Filters: [new(nameof(Customer.City), "Teramo")],
    Sorts: [new(nameof(Customer.Id))]));
```

Questa query carica clienti con città Teramo e li ordina per Id. Va eseguita su un editor pulito. Per una ricerca grafica, QBEForm (Query By Example) consente di scegliere campi, operatori e valori senza scrivere SQL nella form.

In [DemoQueryUi.cs](../../samples/Shared.PasseroDemo.UI/DemoQueryUi.cs) la demo crea il QBEForm in questo modo; il frammento adattato a Customer assume un editor corrente pulito e un navigator con una sola registrazione:

```csharp
var definition = QbeQuery<Customer>.ForEntity();
var qbe = new QbeSession<Customer>(
    definition, vm.Repository, vm,
    canApply: () => !nav.HasPendingEditor);

using var find = new QBEForm<Customer>(qbe);
```

Mostra la form dal contesto UI, senza permettere alla maschera principale di cambiare o chiudere la sessione finché la ricerca è aperta. La demo implementa questo passaggio con ShowAsync. Evita di applicare la ricerca con modifiche pendenti. Search mostra un'anteprima indipendente; Apply trasferisce i criteri al ViewModel quando consentito. Cancel lascia l'editor invariato se non si è già applicata la ricerca.

Per scegliere un record da riportare in un campo (lookup), usa invece QbeSession senza ViewModel di destinazione e QbeSelectionMode.Single: il dialog restituisce la selezione, non ricarica la scheda. Apri Sales nella demo e prova il lookup Title. Il codice salva il titolo e il prezzo proposto nel buffer soltanto per una riga New; il database cambia solo al Save.

## Lezione 9 - Una testata con piu righe (Master/Detail)

Prendiamo un ordine di vendita:

```text
Ordine 123        (master: Salesmaster)
   |
   +-- Libro A    (detail: Salesdetail, ord_num = 123)
   +-- Libro B    (detail: Salesdetail, ord_num = 123)
```

Nel Model Salesmaster il codice ord_num è una chiave generata dal database. Salesdetail ha una chiave composta da ord_num e title_id. Le righe di un altro ordine non devono apparire in questa schermata.

La demo crea due ViewModel nella stessa sessione. In [DemoEditors.cs](../../samples/Passero.Framework.NT.PasseroDemo/DemoEditors.cs) trovi MasterDetailCoordinator e ForeignKeyBinding, che associano il codice della testata al campo corrispondente della riga.

Una View master/detail ha due gruppi di caselle, due griglie, quattro BindingSource (uno di edit e uno di righe per ciascun Model), ma **un solo DataNavigatorBar**.

- Inizialmente è attivo il ViewModel master.
- Quando si cambia ordine, si aggiornano le righe del nuovo ordine con il coordinator, attendendo il completamento.
- Quando si entra nel detail si chiede al navigator di attivare il ViewModel detail. Se la richiesta è rifiutata, il contesto rimane quello precedente.
- Premendo New sul detail, il coordinator inizializza il codice della testata già salvata. Non lo si fa digitare all'utente.
- Save salva l'editor attivo; non salva automaticamente l'intero ordine.
- Se il dettaglio è sporco, si salva o si annulla prima di cambiare master.

Nelle form reali il metodo `Nav.ConfigureAfterDispatch(AfterDispatchAsync)` collega un follow-up atteso che aggiorna lo scope dopo i comandi master. Non eseguire un nuovo Load della griglia detail all'interno di una notifica del ViewModel: si rischia di avviare un'operazione mentre la precedente non è conclusa. Se la sincronizzazione fallisce, le righe vecchie non devono essere presentate come quelle del nuovo master.

Fonti: [SalesForm WinForms-NT](../../samples/Passero.Framework.NT.PasseroDemo.WinFormsNT/SalesForm.cs), [SalesForm Wisej](../../samples/Passero.Framework.NT.PasseroDemo.Wisej/SalesForm.cs) e [MasterDetailPage](../../samples/Shared.PasseroDemo.UI/MasterDetailPage.cs).

### Prova

Apri Sales, crea una testata e salvala. Passa alle righe, premi New, scegli un titolo e una quantità. Il codice ordine è ereditato e il prezzo è proposto dalla selezione. Salva. Prova poi a cambiare testata mentre una riga ha modifiche non salvate: il cambio va rifiutato. Risolvi le modifiche e riprova.

### Quando serve la Unit of Work

I due Save normali sono due operazioni autonome. Se la testata e le righe devono esistere tutte insieme o nessuna, usa una UnitOfWork esplicita. In DemoEditors.CreateOrderWithLineAsync il codice reale è:

```csharp
await using var unit = _session.CreateUnitOfWork();

var parent = unit.Enqueue<Salesmaster>(
    [new(ChangeKind.Insert, header)]);

var child = unit.EnqueueDependent<Salesmaster, Salesdetail>(
    parent, 0,
    [new(ChangeKind.Insert, line)],
    new ForeignKeyBinding(
        nameof(Salesmaster.ord_num), nameof(Salesdetail.ord_num)));

await unit.CommitAsync(ct);
return (parent.Values.Single(), child.Values.Single());
```

header e line sono Model preparati e staccati dalle form. Il codice prodotto dalla testata passa alla riga all'interno della transazione. Se una scrittura precedente al commit fallisce, non si pubblica un risultato parziale; in caso di esito di commit incerto occorre verificare il database prima di ripetere una richiesta. Dopo un commit riuscito, ricarica esplicitamente gli editor interessati.

La stessa idea vale se Dapper gestisce la testata ed EF le righe: con HybridRepositoryFactory la Unit of Work usa la stessa connessione e transazione locale. Non usare due database o due Save indipendenti aspettandoti l'atomicità. Vedi [Hybrid ORM](../F21.3.1-Hybrid-ORM.md).

## Lezione 10 - Aggiungere una stampa

QBEReport serve a scegliere i criteri di un report e produrre l'output. Non è necessario duplicare il codice di ricerca della maschera.

Nella demo premi Print in Publishers o Sales. Il report usa i criteri fissi dell'editor; nel detail devono restare limitati all'ordine corrente. In DemoQueryUi.Report si costruisce il report con il repository e il presenter della piattaforma. La demo standard produce HTML; la modalità opzionale RDLC ha integrazioni specifiche per Wisej e WinForms-NT. Non presupporre che tali integrazioni siano comprese nei package consolidati.

Per gli esempi completi vedi [DemoQueryUi.cs](../../samples/Shared.PasseroDemo.UI/DemoQueryUi.cs), [report e output](07-Reporting.md) e [Quickstart](../F21.3-Quickstart.md). Anteprima ed esportazione non garantiscono la stampa fisica o la fedeltà di ogni template.

## Verifica finale - Hai creato una buona maschera?

- [ ] Il Model è una classe C# e non conosce la UI.
- [ ] Le regole del Model e i vincoli del database sono coerenti.
- [ ] La scelta Dapper/EF/Hybrid avviene nella composizione, non nei pulsanti.
- [ ] La form possiede due sorgenti distinte: edit e righe confermate.
- [ ] New non ripropone i valori del precedente record.
- [ ] Undo non scrive nel database e Save mostra i dati solo dopo l'esito confermato.
- [ ] Per ogni operazione controllo disponibilità e risultato; non ripeto un commit incerto.
- [ ] Gli errori di conversione risultano visibili e non vengono ignorati.
- [ ] Il master/detail ha un solo navigator e aggiorna in modo esplicito il detail.
- [ ] Una transazione multi-model è esplicita.
- [ ] QBE preview e lookup non salvano record; i criteri fissi non sostituiscono le autorizzazioni.
- [ ] La form non accede al database quando è aperta nel designer.
- [ ] La chiusura scollega gli eventi e rilascia ciò che la form possiede.
- [ ] Verifico entrambe le UI e gli ORM che distribuisco realmente.

### Dove proseguire

Queste lezioni introducono i percorsi ordinari per applicazioni .NET 10. Per approfondire: [manuale di architettura](01-Architecture.md), [editing e transazioni](03-Editing-and-transactions.md), [ricerche e QBE](04-Queries-and-search.md), [sessioni e sicurezza](06-Sessions-and-security.md), [manuale PasseroDemo](08-PasseroDemo.md) e [contratti API](../F21.3-API-reference.md).

Le demo usano SQLite in ambiente isolato. Per un'applicazione reale prova il DBMS e lo schema di produzione in un ambiente di test, con autorizzazioni e concorrenza. Le verifiche Core AOT non implicano compatibilità AOT di tutti gli ORM e delle UI; il full browser AOT WinForms-NT rimane non validato. Il browser non deve ricevere credenziali del database. Consulta [deployment e limitazioni](../F21.2-Deployment.md).

**In sintesi:** definisci i dati e le loro regole nel Model, riusa ViewModel<T> o specializzalo solo quando serve, collega la View tramite gli adapter e DataNavigator. Lascia al repository il compito di leggere e scrivere. Questa è la parte ripetitiva che PasseroFramework-NT vuole evitare di farti riscrivere per ogni maschera.
