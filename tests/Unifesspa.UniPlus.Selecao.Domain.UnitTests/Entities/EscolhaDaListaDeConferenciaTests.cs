namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EscolhaDaListaDeConferenciaTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly Guid Lista = Guid.CreateVersion7();
    private static readonly DateTimeOffset Instante = new DateTimeOffset(2027, 1, 20, 9, 30, 0, TimeSpan.FromHours(-3)).AddTicks(7);
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade", "Fernanda Drumond");

    [Fact(DisplayName = "A primeira escolha é a de número 1, com a lista de origem, a autoria e o instante em UTC na precisão do banco")]
    public void Registrar_Primeira_GuardaOsDados()
    {
        EscolhaDaListaDeConferencia escolha = Registrar(null, Copiada(DoisItens()));

        (escolha.ProcessoSeletivoId, escolha.BancaId, escolha.Numero).Should().Be((Processo, Banca, 1));
        (escolha.ListaId, escolha.ListaCodigo, escolha.ListaNome).Should().Be((Lista, "ANALISE_DOCUMENTAL", "Análise documental"));
        (escolha.EscolhidaPorEmissor, escolha.EscolhidaPorContaId, escolha.EscolhidaPorNome).Should()
            .Be((Autora.Emissor, Autora.ContaId, Autora.Nome));
        escolha.Id.Should().NotBeEmpty();
        escolha.EscolhidaEm.Should().BeExactly(new DateTimeOffset(2027, 1, 20, 12, 30, 0, TimeSpan.Zero));
    }

    [Fact(DisplayName = "Os itens são copiados na ordem do cadastro, com a posição a partir de 1")]
    public void Registrar_CopiaOsItensNaOrdem()
    {
        EscolhaDaListaDeConferencia escolha = Registrar(null, Copiada(DoisItens()));

        escolha.Itens.Select(static item => (item.Posicao, item.Chave.Valor, item.Texto)).Should()
            .Equal((1, "identidade", "O documento identifica a pessoa."), (2, "assinatura", "O documento está assinado."));
        escolha.Itens.Should().OnlyContain(item => item.EscolhaId == escolha.Id);
    }

    [Fact(DisplayName = "A lista sem item pode ser escolhida")]
    public void Registrar_ListaSemItem() => Registrar(null, Copiada([])).Itens.Should().BeEmpty();

    [Fact(DisplayName = "A escolha seguinte recebe o número seguinte, e a anterior não muda")]
    public void Registrar_Seguinte_NaoAlteraAAnterior()
    {
        EscolhaDaListaDeConferencia primeira = Registrar(null, Copiada(DoisItens()));
        string[] antes = Retrato(primeira);

        EscolhaDaListaDeConferencia segunda = Registrar(primeira, Copiada([Item("identidade", "O documento tem foto.")]));

        segunda.Numero.Should().Be(2);
        segunda.Id.Should().NotBe(primeira.Id);
        Retrato(primeira).Should().Equal(antes);
    }

    [Fact(DisplayName = "A mesma lista com os mesmos itens não muda a escolha, mesmo que o nome tenha mudado no cadastro")]
    public void MudaPara_MesmaListaEMesmosItens()
    {
        EscolhaDaListaDeConferencia escolha = Registrar(null, Copiada(DoisItens()));

        escolha.MudaPara(Copiada(DoisItens())).Should().BeFalse();
        escolha.MudaPara(Copiada(DoisItens()) with { Nome = "Análise dos documentos" }).Should().BeFalse();
    }

    [Theory(DisplayName = "Texto, chave, ordem ou quantidade de itens diferentes mudam a escolha")]
    [InlineData("texto")]
    [InlineData("chave")]
    [InlineData("ordem")]
    [InlineData("item_a_menos")]
    [InlineData("item_a_mais")]
    public void MudaPara_ItensDiferentes(string mudanca)
    {
        EscolhaDaListaDeConferencia escolha = Registrar(null, Copiada(DoisItens()));

        escolha.MudaPara(Copiada(ItensCom(mudanca))).Should().BeTrue();
    }

    [Fact(DisplayName = "Outra lista com os mesmos itens muda a escolha")]
    public void MudaPara_OutraLista() =>
        Registrar(null, Copiada(DoisItens())).MudaPara(Copiada(DoisItens()) with { Id = Guid.CreateVersion7() }).Should().BeTrue();

    [Fact(DisplayName = "Registrar de novo a lista já escolhida é erro de programação")]
    public void Registrar_SemMudanca_Lanca()
    {
        EscolhaDaListaDeConferencia primeira = Registrar(null, Copiada(DoisItens()));

        FluentActions.Invoking(() => Registrar(primeira, Copiada(DoisItens())))
            .Should().Throw<ArgumentException>().WithParameterName("lista");
    }

    [Fact(DisplayName = "A escolha anterior de outro processo ou de outra análise é erro de programação")]
    public void Registrar_AnteriorDeOutraAnalise_Lanca()
    {
        EscolhaDaListaDeConferencia primeira = Registrar(null, Copiada(DoisItens()));
        ListaDeConferenciaCopiada outra = Copiada([]);
        Action[] registros =
        [
            () => EscolhaDaListaDeConferencia.Registrar(Guid.CreateVersion7(), Banca, primeira, outra, Autora, Instante),
            () => EscolhaDaListaDeConferencia.Registrar(Processo, Guid.CreateVersion7(), primeira, outra, Autora, Instante),
        ];

        registros.Should().AllSatisfy(static registro => registro.Should().Throw<ArgumentException>().WithParameterName("anterior"));
    }

    [Fact(DisplayName = "Faltar o processo, a banca, a lista ou o instante é erro de programação")]
    public void Registrar_SemIdentificacaoOuInstante_Lanca()
    {
        ListaDeConferenciaCopiada lista = Copiada(DoisItens());
        Action[] registros =
        [
            () => EscolhaDaListaDeConferencia.Registrar(Guid.Empty, Banca, null, lista, Autora, Instante),
            () => EscolhaDaListaDeConferencia.Registrar(Processo, Guid.Empty, null, lista, Autora, Instante),
            () => EscolhaDaListaDeConferencia.Registrar(Processo, Banca, null, lista with { Id = Guid.Empty }, Autora, Instante),
            () => EscolhaDaListaDeConferencia.Registrar(Processo, Banca, null, lista, Autora, default),
        ];

        registros.Should().AllSatisfy(static registro => registro.Should().Throw<ArgumentOutOfRangeException>());
    }

    private static string[] Retrato(EscolhaDaListaDeConferencia escolha) =>
    [
        $"{escolha.Id} {escolha.Numero} {escolha.ListaId} {escolha.ListaCodigo} {escolha.ListaNome} {escolha.EscolhidaEm:O}",
        $"{escolha.EscolhidaPorEmissor} {escolha.EscolhidaPorContaId} {escolha.EscolhidaPorNome}",
        .. escolha.Itens.Select(static item => $"{item.EscolhaId} {item.Posicao} {item.Chave.Valor} {item.Texto}"),
    ];

    private static EscolhaDaListaDeConferencia Registrar(EscolhaDaListaDeConferencia? anterior, ListaDeConferenciaCopiada lista) =>
        EscolhaDaListaDeConferencia.Registrar(Processo, Banca, anterior, lista, Autora, Instante);

    private static ListaDeConferenciaCopiada Copiada(IReadOnlyList<ItemDaListaCopiado> itens) =>
        new(Lista, "ANALISE_DOCUMENTAL", "Análise documental", itens);

    private static IReadOnlyList<ItemDaListaCopiado> DoisItens() =>
        [Item("identidade", "O documento identifica a pessoa."), Item("assinatura", "O documento está assinado.")];

    private static IReadOnlyList<ItemDaListaCopiado> ItensCom(string mudanca)
    {
        IReadOnlyList<ItemDaListaCopiado> itens = DoisItens();
        return mudanca switch
        {
            "texto" => [itens[0], itens[1] with { Texto = "O documento está assinado e datado." }],
            "chave" => [itens[0], itens[1] with { Chave = ChaveLocal.Criar("data").Value }],
            "ordem" => [itens[1], itens[0]],
            "item_a_menos" => [itens[0]],
            _ => [.. itens, Item("validade", "O documento está na validade.")],
        };
    }

    private static ItemDaListaCopiado Item(string chave, string texto) => new(ChaveLocal.Criar(chave).Value, texto);
}
