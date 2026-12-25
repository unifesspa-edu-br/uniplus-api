namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ListaDeConferenciaDaAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas.CenarioDoCadastroDasBancas;

public sealed class EscolherListaDeConferenciaCommandHandlerTests
{
    private static readonly string Indisponivel = $"listaDeConferenciaId: {ListaDeConferenciaDaAnaliseErrorCodes.Indisponivel}";
    private static readonly string ComCondicao = $"listaDeConferenciaId: {ListaDeConferenciaDaAnaliseErrorCodes.ComCondicao}";

    private static readonly string[][] RecusasNaOrdem =
    [
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [CadastroDaBancaErrorCodes.RevisaoNaoInformada],
        [CadastroDaBancaErrorCodes.Desatualizado],
        [Indisponivel],
        [Indisponivel],
        [ComCondicao],
        [],
    ];

    private readonly CenarioDoCadastroDasBancas _cenario = new();

    [Fact(DisplayName = "As recusas saem na ordem: permissão, análise, revisão, lista não disponível e lista com item que tem condição")]
    public async Task Escolher_CorrigindoUmaRecusaPorVez_SegueAOrdem()
    {
        List<string[]> recusas = await TentarCorrigindoUmaRecusaPorVezAsync();

        recusas.Should().BeEquivalentTo(RecusasNaOrdem, static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "Repetir a lista não cria registro; mudar o texto de um item ou trocar de lista cria, e os anteriores ficam")]
    public async Task Escolher_RegistraSoAsMudancas()
    {
        Guid documentos = _cenario.ListaNoCadastro("Documentos", itens: Item("Documento legível"));
        string primeira = await EscolhidaAsync(documentos, "\"0\"");
        string repetida = await EscolhidaAsync(documentos, primeira);
        _cenario.ListaNoCadastro("Documentos", documentos, Item("Documento legível e inteiro"));
        string mudada = await EscolhidaAsync(documentos, repetida);
        string trocada = await EscolhidaAsync(_cenario.ListaNoCadastro("Renda", itens: Item("Renda comprovada")), mudada);

        new[] { primeira, repetida, mudada, trocada }.Should().Equal("\"1\"", "\"1\"", "\"2\"", "\"3\"");
        _cenario.Processo.EscolhasDeLista.Escolhas.Select(static escolha => (escolha.Numero, escolha.ListaNome, escolha.Itens.Single().Texto))
            .Should().Equal((1, "Documentos", "Documento legível"), (2, "Documentos", "Documento legível e inteiro"), (3, "Renda", "Renda comprovada"));
    }

    [Fact(DisplayName = "A escolha registra a análise, a lista, os itens copiados na ordem, quem escolheu e quando")]
    public async Task Escolher_CopiaALista()
    {
        Guid lista = _cenario.ListaNoCadastro("Documentos", itens: [Item("Legível", "legivel"), Item("Assinado", "assinado")]);

        await EscolhidaAsync(lista, "\"0\"");

        EscolhaDaListaDeConferencia escolha = _cenario.Processo.EscolhasDeLista.Escolhas.Single();
        (escolha.BancaId, escolha.ListaId, escolha.ListaCodigo, escolha.EscolhidaPorNome, escolha.EscolhidaEm)
            .Should().Be((_cenario.Documental, lista, "DOCUMENTOS", "Rebeca de Teste", CenarioDaFormaDeEncaminhamento.Agora));
        escolha.Itens.Select(static item => (item.Posicao, item.Chave.Valor, item.Texto))
            .Should().Equal((1, "legivel", "Legível"), (2, "assinado", "Assinado"));
    }

    [Fact(DisplayName = "A banca é bloqueada antes de ler a escolha em vigor")]
    public async Task Escolher_BloqueiaAntesDeLer()
    {
        await EscolhidaAsync(_cenario.ListaNoCadastro("Documentos", itens: Item("Documento legível")), "\"0\"");

        _cenario.Processo.Roteiro.Should().Equal(
            "trava o processo", "lê a versão vigente", "trava a primeira banca", "lê a escolha da lista", "inclui a escolha da lista", "salva");
    }

    private static ItemDaListaDeConferenciaView Item(string texto, string chave = "documento", bool temCondicao = false) =>
        new(chave, texto, temCondicao);

    private async Task<string> EscolhidaAsync(Guid lista, string etag)
    {
        Result<RevisaoDoRegistro> escolhida = await _cenario.EscolherLista(_cenario.Documental, lista, Lida(etag));
        escolhida.IsSuccess.Should().BeTrue(escolhida.Error?.Message);
        return escolhida.Value!.ETag;
    }

    private async Task<List<string[]>> TentarCorrigindoUmaRecusaPorVezAsync()
    {
        Guid comCondicao = _cenario.ListaNoCadastro("Renda", itens: Item("Renda", temCondicao: true));
        Guid valida = _cenario.ListaNoCadastro("Documentos", itens: Item("Documento legível"));
        return
        [
            await _cenario.SemPermissaoAsync(() => TentarAsync(_cenario.SegundaDocumental, null, PrecondicaoIfMatch.Ausente)),
            await TentarAsync(_cenario.SegundaDocumental, null, PrecondicaoIfMatch.Ausente),
            await TentarAsync(_cenario.Documental, null, PrecondicaoIfMatch.Curinga),
            await TentarAsync(_cenario.Documental, null, Lida("\"1\"")),
            await TentarAsync(_cenario.Documental, null, Lida("\"0\"")),
            await TentarAsync(_cenario.Documental, Guid.CreateVersion7(), Lida("\"0\"")),
            await TentarAsync(_cenario.Documental, comCondicao, Lida("\"0\"")),
            await TentarAsync(_cenario.Documental, valida, Lida("\"0\"")),
        ];
    }

    private Task<string[]> TentarAsync(Guid banca, Guid? lista, PrecondicaoIfMatch lida) =>
        RecusasAsync(_cenario.EscolherLista(banca, lista, lida));
}
