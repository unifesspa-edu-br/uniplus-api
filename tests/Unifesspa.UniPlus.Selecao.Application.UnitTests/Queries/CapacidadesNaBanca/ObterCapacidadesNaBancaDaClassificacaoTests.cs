namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CapacidadesNaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>
/// A capacidade de emitir o parecer sobre a classificação lista as bancas, de fase ou de etapa, que avaliam a classificação e em
/// que a permissão é concedida, tenha a fase começado ou não.
/// </summary>
public sealed class ObterCapacidadesNaBancaDaClassificacaoTests : CapacidadesNaBancaTestsBase
{
    private const string Classificacao = "CLASSIFICACAO";

    private readonly BancaRequerida _bancaDaFase = BancasDeTeste.DaFase(TipoDeBanca.AvaliadoraDaClassificacao);
    private readonly BancaDaEtapa _bancaDaEtapa = BancasDeTeste.DaEtapa(TipoDeBanca.AvaliadoraDaClassificacao, Chave("avaliadora_da_etapa"));

    private FaseCronograma FaseDaClassificacao(DateTimeOffset? inicio = null) => FaseCronograma.Criar(
        Chave("fase_classificacao"),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), Classificacao, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, inicio, inicio?.AddDays(10), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], null), [_bancaDaFase]).Value!;

    private FaseCronograma PublicarClassificacao(DateTimeOffset? inicio = null)
    {
        FaseCronograma fase = FaseDaClassificacao(inicio);
        Publicar(Configuracao([fase], Etapa("nota", "NOTA", notaDeOrigemNoEnem: false, Classificacao, [_bancaDaEtapa])));
        return fase;
    }

    [Fact(DisplayName = "a banca da fase e a banca de etapa que avaliam a classificação são listadas, cada uma com o nome")]
    public async Task BancaDaFaseEDaEtapa_ListaAsDuas()
    {
        FaseCronograma fase = PublicarClassificacao();
        Permitir(PermissaoSelecao.InscricoesEmitirParecerDeClassificacao);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        string nome = $"{TipoDeBanca.AvaliadoraDaClassificacao.Rotulo()} 1";
        resultado.Value!.EmitirParecerDaClassificacao.Should().BeTrue();
        resultado.Value.BancasDaClassificacao.Should().BeEquivalentTo(
            [new BancaParaEmitirParecerDto(fase.Id, _bancaDaFase.Id, nome), new BancaParaEmitirParecerDto(fase.Id, _bancaDaEtapa.Id, nome)]);
    }

    [Fact(DisplayName = "a banca da fase que ainda não começou é listada")]
    public async Task FaseNaoIniciada_ListaABanca()
    {
        PublicarClassificacao(DivulgacaoDeTeste.DentroDoPeriodo.AddDays(30));
        Permitir(PermissaoSelecao.InscricoesEmitirParecerDeClassificacao, _bancaDaFase.Id);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.BancasDaClassificacao.Should().ContainSingle().Which.BancaId.Should().Be(_bancaDaFase.Id);
    }

    [Fact(DisplayName = "cada banca listada é resolvida pelo ato que a emissão do parecer da classificação confere")]
    public async Task CadaBancaListada_TemAto()
    {
        PublicarClassificacao();
        Permitir(PermissaoSelecao.InscricoesEmitirParecerDeClassificacao);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.BancasDaClassificacao.Should().HaveCount(2);
        foreach (BancaParaEmitirParecerDto banca in resultado.Value.BancasDaClassificacao)
        {
            AtoAutorizadoDaBanca? ato = await ResolvedorDaClassificacao().ResolverAsync(_processoId, banca.FaseId, banca.BancaId, CancellationToken.None);
            ato!.Vinculos.BancaId.Should().Be(banca.BancaId);
        }
    }

    [Theory(DisplayName = "a permissão de um parecer não dá a capacidade do outro")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PermissaoDeUmParecer_NaoDaADoOutro(bool soDaClassificacao)
    {
        FaseCronograma homologacao = FaseQueConfirmaOInep("HOMOLOGACAO", 1, 2026, [BancaDeHomologacao("homologacao")]);
        Publicar(Configuracao([homologacao, FaseDaClassificacao()], EtapaDaNota("HOMOLOGACAO")));
        Permitir(soDaClassificacao
            ? PermissaoSelecao.InscricoesEmitirParecerDeClassificacao
            : PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        (resultado.Value!.EmitirParecerDaClassificacao, resultado.Value.BancasDaClassificacao.Count)
            .Should().Be((soDaClassificacao, soDaClassificacao ? 1 : 0));
        (resultado.Value.DecidirHomologacao, resultado.Value.BancasDeHomologacao.Count)
            .Should().Be((!soDaClassificacao, soDaClassificacao ? 0 : 1));
    }

    [Fact(DisplayName = "o processo sem banca que avalie a classificação responde falso e lista vazia")]
    public async Task SemBancaDaClassificacao_FalsoEListaVazia()
    {
        Vigente(FaseQueConfirmaOInep("HOMOLOGACAO", 1, 2026, [BancaDeHomologacao("homologacao")]));
        Responder(ResultadoDoAcesso.Permitido);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Value!.EmitirParecerDaClassificacao.Should().BeFalse();
        resultado.Value.BancasDaClassificacao.Should().BeEmpty();
    }

    [Theory(DisplayName = "sem permissão ou designação, com impedimento ou com o termo pendente, a capacidade é falsa, sem erro")]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente)]
    public async Task RecusaDoAcesso_FalsoEListaVazia(ResultadoDoAcesso recusa)
    {
        PublicarClassificacao();
        Responder(recusa);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.EmitirParecerDaClassificacao.Should().BeFalse();
        resultado.Value.BancasDaClassificacao.Should().BeEmpty();
    }

    [Fact(DisplayName = "a identidade incompleta ao conferir a banca da classificação recusa a consulta inteira")]
    public async Task IdentidadeIncompleta_Recusa()
    {
        PublicarClassificacao();
        Responder(ResultadoDoAcesso.IdentidadeIncompleta);

        Result<CapacidadesNaBancaDto> resultado = await ConsultarAsync();

        resultado.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.IdentidadeIncompleta);
    }

    [Fact(DisplayName = "a configuração vigente que não se lê é falha, e não lista vazia")]
    public async Task ConfiguracaoQueNaoSeLe_Falha()
    {
        PublicarClassificacao();
        _codecs.LeAVersao(Arg.Any<string>()).Returns(false);

        Result<IReadOnlyList<BancaComAtoAutorizado>> bancas =
            await ResolvedorDaClassificacao().ContextosAsync(_processoId, CancellationToken.None);

        bancas.Error!.Code.Should().Be(ErrosCodecEnvelope.VersaoDesconhecida);
    }
}
