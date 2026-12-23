namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Resultados;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Lê o edital publicado, com o ajuste que o teste pede para cada versão.</summary>
internal sealed class EditalAjustadoNoTeste : IRegistroCodecsEnvelope
{
    private readonly EnvelopeCodec _leitor = new();
    private readonly Dictionary<Guid, Func<ConfiguracaoPublicada, ConfiguracaoPublicada>> _ajustes = [];

    public void Ajustar(Guid versaoId, Func<ConfiguracaoPublicada, ConfiguracaoPublicada> ajuste) => _ajustes.Add(versaoId, ajuste);

    public bool LeAVersao(string schemaVersion) => _leitor.LeAVersao(schemaVersion);

    public Result<EnvelopeReidratado> Reidratar(VersaoConfiguracao versao)
    {
        EnvelopeReidratado lido = _leitor.Reidratar(versao).Value!;
        ConfiguracaoPublicada configuracao = _ajustes.TryGetValue(versao.Id, out Func<ConfiguracaoPublicada, ConfiguracaoPublicada>? ajuste)
            ? ajuste(lido.Configuracao)
            : lido.Configuracao;

        return Result<EnvelopeReidratado>.Success(new(
            configuracao, lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo));
    }

    /// <summary>A configuração sem oferta de vaga alguma.</summary>
    public static ConfiguracaoPublicada SemOfertas(ConfiguracaoPublicada publicada)
    {
        VagasDeclaradas vagas = publicada.Vagas;
        return Com(publicada, publicada.Cronograma, new(
            [], vagas.OpcoesDeCurso, vagas.AplicaFada, vagas.Fada, vagas.Cascata, vagas.AtendimentoEspecializado, vagas.Preenchimento));
    }

    /// <summary>A configuração com a unidade responsável pela fase dada renomeada.</summary>
    public static ConfiguracaoPublicada ComUnidadeRenomeada(ConfiguracaoPublicada publicada, string codigoDaFase)
    {
        FaseCronograma fase = CenarioDosResultados.Fase(publicada, codigoDaFase);
        fase.RecopiarUnidadeResponsavel(new(fase.UnidadeResponsavel!.OrigemId, "CTIC", "CTIC", "Centro de Tecnologia da Informação"));
        return publicada;
    }

    /// <summary>A configuração em que a fase dada não tem unidade responsável, o que a publicação não permite.</summary>
    public static ConfiguracaoPublicada SemUnidade(ConfiguracaoPublicada publicada, string codigoDaFase) =>
        ComAFaseRefeita(publicada, codigoDaFase, static fase => Refazer(fase, unidade: null, fase.TiposDeDecisao));

    /// <summary>A configuração em que a fase dada não decide a classificação.</summary>
    public static ConfiguracaoPublicada SemDecisaoDeClassificacao(ConfiguracaoPublicada publicada, string codigoDaFase) =>
        ComAFaseRefeita(publicada, codigoDaFase, static fase => Refazer(
            fase, fase.UnidadeResponsavel, fase.TiposDeDecisao.Where(static tipo => tipo != TipoMotivoDeDecisao.Classificacao)));

    private static ConfiguracaoPublicada ComAFaseRefeita(
        ConfiguracaoPublicada publicada, string codigoDaFase, Func<FaseCronograma, FaseCronograma> refazer)
    {
        CronogramaDeclarado cronograma = publicada.Cronograma;
        return Com(publicada, new(
            cronograma.Localidade, cronograma.AlgoritmoContagemPrazo,
            [.. cronograma.CronogramaFases.Select(fase => fase.Codigo == codigoDaFase ? refazer(fase) : fase)],
            cronograma.ConferenciasDasBancas), publicada.Vagas);
    }

    private static FaseCronograma Refazer(
        FaseCronograma fase, UnidadeResponsavelSnapshot? unidade, IEnumerable<TipoMotivoDeDecisao> tiposDeDecisao) =>
        FaseCronograma.Criar(
            fase.Chave,
            OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao),
            new(fase.Ordem, fase.Inicio, fase.Fim, unidade),
            new(Produtos: [.. fase.Produtos], RegraRecurso: null, TiposDeDecisao: [.. tiposDeDecisao.Select(static tipo => tipo.Codigo())]),
            bancasRequeridas: []).Value!;

    private static ConfiguracaoPublicada Com(ConfiguracaoPublicada publicada, CronogramaDeclarado cronograma, VagasDeclaradas vagas) =>
        new(cronograma, publicada.Avaliacao, vagas, publicada.Exigencias, publicada.Coleta, publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel);
}
