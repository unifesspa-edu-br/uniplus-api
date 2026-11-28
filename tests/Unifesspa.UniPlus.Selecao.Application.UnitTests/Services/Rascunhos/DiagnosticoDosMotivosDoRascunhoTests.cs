namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>
/// Os motivos de decisão do documento viram avisos do salvamento, sem recusar o rascunho: a chave de fase ou de etapa que o documento
/// não declara, o motivo que o catálogo não conhece, o motivo repetido e o motivo que o catálogo desativou. Cada aviso vem da leitura
/// do documento e aponta o item pela posição enviada. O catálogo é lido uma vez para o documento inteiro, e só depois de o acesso à
/// unidade ter sido decidido.
/// </summary>
public sealed class DiagnosticoDosMotivosDoRascunhoTests
{
    private const string Legivel = "DOCUMENTO_LEGIVEL";
    private const string Renda = "RENDA_COMPROVADA";
    private const string Desativado = "CADUNICO_ANTIGO";

    private readonly CenarioDoRascunho _cenario = new();

    public DiagnosticoDosMotivosDoRascunhoTests()
    {
        _cenario.Motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([Motivo(Legivel), Motivo(Renda), MotivoDesativado(Desativado)]);
        _cenario.FasesCanonicas.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new FaseCanonicaView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);
        _cenario.TiposDeEtapa.ListarAtivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoEtapaView(Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova objetiva", null, new AvaliacaoDasEtapasView(true, true, false, false, []))]);
    }

    private static MotivoDeDecisao Motivo(string codigo) =>
        MotivoDeDecisao.Criar(new CamposDoMotivo("ISENCAO_DA_TAXA", codigo, "Descrição de teste", FundamentoIsencao.CadastroUnico.Codigo(), SentidoDoMotivo.Favoravel)).Value!;

    private static MotivoDeDecisao MotivoDesativado(string codigo)
    {
        MotivoDeDecisao motivo = Motivo(codigo);
        motivo.Desativar();
        return motivo;
    }

    private static string Item(string lugar, string codigo) =>
        $$"""{ {{lugar}}, "tipoDeDecisaoCodigo": "ISENCAO_DA_TAXA", "codigo": "{{codigo}}" }""";

    private static string NaFase(string codigo, string chave = "inscricao") => Item($"\"faseChave\": \"{chave}\"", codigo);

    private static string NaEtapa(string codigo, string chave = "prova_objetiva") => Item($"\"etapaChave\": \"{chave}\"", codigo);

    private static string Documento(params string[] motivos) => $$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "identificacao": { "nome": "Processo fictício", "unidadeAdministradoraCodigo": "CEPS" },
          "cronograma": { "fases": [ { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO" } ] },
          "etapas": [ { "chave": "prova_objetiva", "tipoEtapaCodigo": "PROVA_OBJETIVA", "faseChave": "inscricao" } ],
          "motivosDeDecisao": [ {{string.Join(", ", motivos)}} ],
          {{CenarioDoRascunho.SemProvaPresencial}} }
        """;

    private async Task<(string? Ponteiro, string Codigo)[]> Avisos(params string[] motivos) =>
        [.. (await _cenario.DiagnosticarOSalvamentoAsync(Documento(motivos)))
            .Where(static causa => causa.Field!.StartsWith("/motivosDeDecisao", StringComparison.Ordinal))
            .Select(static causa => (causa.Field, causa.Error.Code))];

    [Fact(DisplayName = "Os motivos conhecidos do catálogo, na fase e na etapa do documento, não têm aviso")]
    public async Task MotivosConformes_NaoTemAviso() =>
        (await Avisos(NaFase(Legivel), NaEtapa(Renda))).Should().BeEmpty();

    [Fact(DisplayName = "O motivo que o catálogo não conhece é aviso no campo do código")]
    public async Task MotivoForaDoCatalogo_ApontaOCodigo() =>
        (await Avisos(NaFase("MOTIVO_DESCONHECIDO"))).Should().Equal(("/motivosDeDecisao/0/codigo", MotivoDeDecisaoErrorCodes.NaoEncontrado));

    [Fact(DisplayName = "A chave de fase que o documento não declara é aviso no campo da chave")]
    public async Task ChaveDeFaseInexistente_ApontaAChave() =>
        (await Avisos(NaFase(Legivel, "fase_inexistente"))).Should().Equal(("/motivosDeDecisao/0/faseChave", MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada));

    [Fact(DisplayName = "O motivo repetido no mesmo lugar é aviso na segunda ocorrência")]
    public async Task MotivoRepetido_ApontaASegundaOcorrencia() =>
        (await Avisos(NaFase(Legivel), NaFase(Legivel))).Should().Equal(("/motivosDeDecisao/1", MotivoDeDecisaoErrorCodes.JaEscolhido));

    [Fact(DisplayName = "O motivo que o catálogo desativou depois de escolhido é aviso no item, pela posição enviada")]
    public async Task MotivoDesativado_ApontaOItem() =>
        (await Avisos(NaFase(Legivel), NaEtapa(Desativado))).Should().Equal(("/motivosDeDecisao/1", MotivoDeDecisaoErrorCodes.MotivoDesativado));

    [Fact(DisplayName = "O catálogo é lido uma vez para todos os motivos do documento, e não um a um")]
    public async Task Catalogo_ELidoUmaVez()
    {
        await Avisos(NaFase(Legivel), NaEtapa(Legivel), NaFase(Renda), NaEtapa(Renda));

        await _cenario.Motivos.Received(1).ListarPorCodigosAsync(
            Arg.Is<IReadOnlyCollection<(string Codigo, string? Complemento)>>(pares => pares.Count == 2), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O documento sem motivo não consulta o catálogo de motivos")]
    public async Task SemMotivos_NaoConsultaOCatalogo()
    {
        await Avisos();

        await _cenario.Motivos.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }

    [Fact(DisplayName = "O rascunho é salvo mesmo com o aviso do motivo, e a resposta traz o aviso")]
    public async Task ComAviso_ORascunhoESalvo()
    {
        Result<RascunhoSalvoDto> resultado = await CriarRascunhoDeProcessoSeletivoCommandHandler.Handle(
            new CriarRascunhoDeProcessoSeletivoCommand(Documento(NaFase("MOTIVO_DESCONHECIDO"))),
            _cenario.Preparacao,
            _cenario.UnidadesDoDocumento,
            _cenario.Rascunhos,
            _cenario.UnitOfWork,
            _cenario.Diagnostico,
            CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Diagnosticos.Select(static causa => causa.Field).Should().Contain("/motivosDeDecisao/0/codigo");
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A pessoa sem permissão na unidade é recusada antes de consultar o catálogo de motivos")]
    public async Task SemPermissao_NaoConsultaOCatalogo()
    {
        _cenario.NaoPodeConfigurarEm(CenarioDoRascunho.Ceps);

        Result<RascunhoSalvoDto> resultado = await CriarRascunhoDeProcessoSeletivoCommandHandler.Handle(
            new CriarRascunhoDeProcessoSeletivoCommand(Documento(NaFase(Legivel))),
            _cenario.Preparacao,
            _cenario.UnidadesDoDocumento,
            _cenario.Rascunhos,
            _cenario.UnitOfWork,
            _cenario.Diagnostico,
            CancellationToken.None);

        resultado.Error!.Code.Should().Be(RascunhoDeProcessoSeletivoErrorCodes.UnidadeForaDaPermissao);
        await _cenario.Motivos.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }
}
