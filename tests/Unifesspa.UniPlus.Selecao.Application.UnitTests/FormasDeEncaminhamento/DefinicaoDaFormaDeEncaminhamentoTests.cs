namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DefinicaoDaFormaDeEncaminhamentoTests
{
    private static readonly string[] Modalidades = ["LI_PPI"];

    private static readonly string ModoInvalido = $"formaDeEncaminhamento: {FormaDeEncaminhamentoErrorCodes.Invalida}";

    private static readonly string[][] RecusasNaOrdem =
    [
        [FormaDeEncaminhamentoErrorCodes.RevisaoNaoInformada],
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada],
        [FormaDeEncaminhamentoErrorCodes.NaoSeAplica, ModoInvalido],
        [ModoInvalido],
        [FormaDeEncaminhamentoErrorCodes.Desatualizada],
        [],
    ];

    private readonly ConfiguracaoComBancasDeTeste _bancas = new ConfiguracaoComBancasDeTeste()
        .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades)
        .ComBancaNaFase("documental_2", TipoDeBanca.AnaliseDocumental, Modalidades)
        .ComBancaNaFase("recursos", TipoDeBanca.AnaliseDeRecursos, null)
        .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"]);

    private Guid Documental => _bancas.DaFase("documental");

    [Fact(DisplayName = "As recusas saem na ordem das conferências: revisão informada, permissão, banca, análise e modo juntos, revisão em vigor")]
    public async Task Definir_CorrigindoUmaRecusaPorVez_SegueAOrdemDasConferencias()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(_bancas);
        cenario.Definir(Documental, FormaDeEncaminhamento.Automatica);

        List<string[]> recusas = await TentarCorrigindoUmaRecusaPorVezAsync(cenario);

        recusas.Should().BeEquivalentTo(RecusasNaOrdem, static opcoes => opcoes.WithStrictOrdering());
    }

    [Theory(DisplayName = "Sem dizer que revisão leu, a definição é recusada antes de qualquer consulta, exista ou não o processo")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Definir_SemRevisao_NaoConsultaNada(bool curinga)
    {
        CenarioDaFormaDeEncaminhamento cenario = new(_bancas);

        Result<FormaDeEncaminhamentoLidaDto> recusa = await cenario.Definir(
            Documental, FormaDeEncaminhamento.Automatica, curinga ? PrecondicaoIfMatch.Curinga : PrecondicaoIfMatch.Ausente);

        (recusa.Error!.Code, recusa.Error.Message).Should().Be((FormaDeEncaminhamentoErrorCodes.RevisaoNaoInformada, "Recarregue a página e tente de novo."));
        cenario.ConsultouAcesso().Should().BeFalse();
        cenario.Roteiro.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem a permissão de designar, nada é bloqueado nem lido, mesmo para quem consulta as bancas")]
    public async Task Definir_SemPermissao_NaoBloqueiaNemLe()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(_bancas);
        cenario.Responder(PermissaoSelecao.BancasDesignar, ResultadoDoAcesso.Negado);

        (await RecusasAsync(cenario.Definir(Documental, FormaDeEncaminhamento.Automatica, Lida(0))))
            .Should().Equal(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);
        cenario.Roteiro.Should().BeEmpty();
    }

    [Fact(DisplayName = "O processo é bloqueado antes de ler a versão, e a banca, antes de ler o modo em vigor")]
    public async Task Definir_BloqueiaAntesDeLer()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(_bancas);

        (await cenario.Definir(Documental, FormaDeEncaminhamento.Automatica, Lida(0))).IsSuccess.Should().BeTrue();

        cenario.Roteiro.Should().Equal(
            "trava o processo", "lê a versão vigente", "trava a banca", "lê a forma em vigor", "inclui a definição", "salva", "lê as mudanças");
    }

    [Theory(DisplayName = "A primeira definição grava, mesmo quando repete o modo manual que já valia, e o aviso some")]
    [InlineData(FormaDeEncaminhamento.Manual, "MANUAL")]
    [InlineData(FormaDeEncaminhamento.Automatica, "AUTOMATICA")]
    public async Task Definir_Primeira_Grava(FormaDeEncaminhamento forma, string codigo)
    {
        CenarioDaFormaDeEncaminhamento cenario = new(_bancas);

        FormaDeEncaminhamentoLidaDto definida = (await cenario.Definir(Documental, forma, Lida(0))).Value!;

        definida.ETag.Should().Be("\"1\"");
        (definida.Forma.Forma.Codigo, definida.Forma.Definida, definida.Forma.Aviso).Should().Be((codigo, true, null));
        MudancaDaFormaDeEncaminhamentoDto mudanca = definida.Forma.Mudancas.Should().ContainSingle().Which;
        (mudanca.Numero, mudanca.FormaAnterior, mudanca.DefinidaEm, mudanca.DefinidaPorNome)
            .Should().Be((1, null, CenarioDaFormaDeEncaminhamento.Agora, "Rebeca de Teste"));
        DefinicaoDaFormaDeEncaminhamento gravada = cenario.Formas.Definicoes.Should().ContainSingle().Which;
        (gravada.DefinidaPorEmissor, gravada.DefinidaPorContaId).Should().Be(("emissor", "conta"));
    }

    [Fact(DisplayName = "Repetir o modo já definido, com a revisão em vigor, responde sem registrar de novo")]
    public async Task Definir_MesmoModo_NaoRegistraDeNovo()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(_bancas);
        cenario.Definir(Documental, FormaDeEncaminhamento.Automatica);

        FormaDeEncaminhamentoLidaDto repetida = (await cenario.Definir(Documental, FormaDeEncaminhamento.Automatica, Lida(1))).Value!;

        repetida.ETag.Should().Be("\"1\"");
        cenario.Formas.Definicoes.Should().ContainSingle();
        cenario.Roteiro.Should().NotContain(["inclui a definição", "salva"]);
    }

    [Fact(DisplayName = "Quem leu antes de outra pessoa mudar recebe o modo em vigor na recusa, e nada é gravado")]
    public async Task Definir_RevisaoAntiga_Recusa()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(_bancas);
        cenario.Definir(Documental, FormaDeEncaminhamento.Automatica);

        DomainError recusa = (await cenario.Definir(Documental, FormaDeEncaminhamento.Manual, Lida(0))).Error!;

        recusa.Code.Should().Be(FormaDeEncaminhamentoErrorCodes.Desatualizada);
        recusa.Message.Should().Be("O modo em vigor agora é «Automático». Recarregue a página antes de mudar.");
        cenario.Formas.Definicoes.Should().ContainSingle();
        cenario.Roteiro.Should().NotContain("salva");
    }

    [Fact(DisplayName = "A análise da etapa se define pela etapa e não muda a da fase")]
    public async Task Definir_NaEtapa_SoMudaAAnaliseDela()
    {
        CenarioDaFormaDeEncaminhamento cenario = new(_bancas);

        (await cenario.Definir(_bancas.DaEtapa("hetero"), FormaDeEncaminhamento.Automatica, Lida(0), _bancas.EtapaDa("hetero"))).IsSuccess.Should().BeTrue();

        (await cenario.Listar()).Value!.Analises.Select(static analise => (analise.BancaDeclaradaId, analise.FormaDeEncaminhamento?.Forma.Codigo))
            .Should().Equal((Documental, "MANUAL"), (_bancas.DaFase("recursos"), null), (_bancas.DaEtapa("hetero"), "AUTOMATICA"));
    }

    [Theory(DisplayName = "A análise com uma só banca aceita os dois modos, inclusive a pré-análise, que confere e pede reenvio sem decidir")]
    [InlineData(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito)]
    [InlineData(TipoDeBanca.PreAnaliseDocumental, PapelDaBanca.ConfereEPedeReenvio)]
    public async Task Definir_UmaSoBanca_SegueOModoDefinido(TipoDeBanca tipo, PapelDaBanca papel)
    {
        ConfiguracaoComBancasDeTeste umaSo = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("unica", TiposDeBancaCopiadosDeTeste.Com(tipo, papel), Modalidades);
        CenarioDaFormaDeEncaminhamento cenario = new(umaSo);
        Guid banca = umaSo.DaFase("unica");

        (await cenario.Definir(banca, FormaDeEncaminhamento.Automatica, Lida(0))).Value!.Forma.Forma.Codigo.Should().Be("AUTOMATICA");
        (await cenario.Definir(banca, FormaDeEncaminhamento.Manual, Lida(1))).Value!.Forma.Forma.Codigo.Should().Be("MANUAL");

        (await cenario.Listar()).Value!.Analises.Should().ContainSingle().Which.FormaDeEncaminhamento!.Etag.Should().Be("\"2\"");
    }

    [Fact(DisplayName = "A banca paralela, que não identifica a análise, não é aceita na definição")]
    public async Task Definir_BancaParalela_NaoEncontrada() =>
        (await RecusasAsync(new CenarioDaFormaDeEncaminhamento(_bancas).Definir(_bancas.DaFase("documental_2"), FormaDeEncaminhamento.Automatica, Lida(0))))
            .Should().Equal(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada);

    private async Task<List<string[]>> TentarCorrigindoUmaRecusaPorVezAsync(CenarioDaFormaDeEncaminhamento cenario)
    {
        List<string[]> recusas = [];
        foreach ((ResultadoDoAcesso acesso, Guid banca, FormaDeEncaminhamento? forma, PrecondicaoIfMatch lida) in Tentativas(Guid.CreateVersion7()))
        {
            cenario.Responder(PermissaoSelecao.BancasDesignar, acesso);
            recusas.Add(await RecusasAsync(cenario.Definir(banca, forma, lida)));
        }

        return recusas;
    }

    // Cada tentativa corrige só o que a anterior recusou; o que ainda está errado deve aparecer em seguida. A última é aceita.
    private (ResultadoDoAcesso Acesso, Guid Banca, FormaDeEncaminhamento? Forma, PrecondicaoIfMatch Lida)[] Tentativas(Guid inexistente) =>
    [
        (ResultadoDoAcesso.Negado, inexistente, null, PrecondicaoIfMatch.Ausente),
        (ResultadoDoAcesso.Negado, inexistente, null, Lida(0)),
        (ResultadoDoAcesso.Permitido, inexistente, null, Lida(0)),
        (ResultadoDoAcesso.Permitido, _bancas.DaFase("recursos"), null, Lida(0)),
        (ResultadoDoAcesso.Permitido, Documental, null, Lida(0)),
        (ResultadoDoAcesso.Permitido, Documental, FormaDeEncaminhamento.Manual, Lida(0)),
        (ResultadoDoAcesso.Permitido, Documental, FormaDeEncaminhamento.Manual, Lida(1)),
    ];

    internal static PrecondicaoIfMatch Lida(int revisao) => PrecondicaoIfMatch.DeTags([$"\"{revisao}\""]);

    private static async Task<string[]> RecusasAsync(Task<Result<FormaDeEncaminhamentoLidaDto>> definicao) =>
        [.. (await definicao).Errors.Select(static erro => erro.Field is null ? erro.Error.Code : $"{erro.Field}: {erro.Error.Code}")];
}
