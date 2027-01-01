namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.HomologacaoDasInscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioConformidadePublicabilidadeEstrutural;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoEnemComCalculoLocal;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.HomologacaoDasInscricoes.CondicoesDeHomologacaoParaTestes;

public sealed class ReferenciaTemporalNaRegraDeHomologacaoTests
{
    private const string ReferenciaAusente = "ProcessoSeletivo.ReferenciaTemporalDadosAusente";
    private static readonly DateOnly DataDaReferencia = new(2026, 1, 31);

    [Fact(DisplayName = "A publicação grava a data de referência do dado citado só no enquadramento da regra de homologação")]
    public void Publicar_EnquadramentoPorFaixaEtariaComData_ResolveAData()
    {
        ProcessoSeletivo processo = ProcessoComEnquadramento("FAIXA_ETARIA", Operador.MaiorIgual, 60);
        processo.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, DataDaReferencia, null).Value!).IsSuccess.Should().BeTrue();

        DatasDeReferenciaDosDados.Resolver(processo.Declaracao(), CadastrosDeTeste.Para(processo), TimeZoneInfo.Utc)
            .Should().ContainSingle().Which.Should().Be(new DatasDeReferenciaDosDados.DataDoDado("FAIXA_ETARIA", DataDaReferencia, null));
        Result<VersaoConfiguracao> resultado = processo.Publicar(CenarioDoEdital());

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "Sem a data de referência, a publicação é recusada só pela referência temporal ausente")]
    public void Publicar_EnquadramentoPorFaixaEtariaSemData_RecusaSoPelaReferenciaAusente()
    {
        ProcessoSeletivo processo = ProcessoComEnquadramento("FAIXA_ETARIA", Operador.MaiorIgual, 60);

        IReadOnlyList<FieldError> conferencia = DatasDeReferenciaDosDados.Conferir(processo.Declaracao(), CadastrosDeTeste.Para(processo));
        Result<VersaoConfiguracao> resultado = processo.Publicar(CenarioDoEdital());

        conferencia.Should().ContainSingle().Which.Error.Code.Should().Be(ReferenciaAusente);
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ReferenciaAusente);
    }

    [Theory(DisplayName = "Idade e maioridade do membro da família citadas só no enquadramento exigem e resolvem a data de referência")]
    [InlineData("IDADE_MEMBRO_FAMILIA", Operador.MaiorIgual, 60)]
    [InlineData("MAIOR_IDADE_MEMBRO_FAMILIA", Operador.Igual, true)]
    public void Publicar_EnquadramentoComDadoDeMembroSemData_RecusaEResolveComAData(string dado, Operador operador, object valor)
    {
        ProcessoSeletivo semData = ProcessoComEnquadramento(dado, operador, valor);
        Result<VersaoConfiguracao> recusado = semData.Publicar(CenarioDoEdital());

        recusado.IsFailure.Should().BeTrue();
        recusado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ReferenciaAusente);

        ProcessoSeletivo comData = ProcessoComEnquadramento(dado, operador, valor);
        comData.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, DataDaReferencia, null).Value!).IsSuccess.Should().BeTrue();
        DatasDeReferenciaDosDados.Resolver(comData.Declaracao(), CadastrosDeTeste.Para(comData), TimeZoneInfo.Utc)
            .Should().ContainSingle().Which.Should().Be(new DatasDeReferenciaDosDados.DataDoDado(dado, DataDaReferencia, null));
        Result<VersaoConfiguracao> aceito = comData.Publicar(CenarioDoEdital());

        aceito.IsSuccess.Should().BeTrue(aceito.Error?.Message);
    }

    [Fact(DisplayName = "A regra de homologação sem enquadramento continua sem exigir data de referência")]
    public void Publicar_RegraSemEnquadramento_NaoExigeData()
    {
        ProcessoSeletivo processo = ProcessoComRegra(HomologacaoDasInscricoesDeTeste.Regra());

        DatasDeReferenciaDosDados.Conferir(processo.Declaracao(), CadastrosDeTeste.Para(processo)).Should().BeEmpty();
        Result<VersaoConfiguracao> resultado = processo.Publicar(CenarioDoEdital());

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    private static ProcessoSeletivo ProcessoComEnquadramento(string dado, Operador operador, object valor)
    {
        CondicaoDnf condicao = CondicaoDnf.Criar(dado, operador, JsonSerializer.SerializeToElement(valor)).Value!;
        PredicadoDnf enquadramento = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        CondicaoDeHomologacao homologacao = CondicaoDeHomologacao.Declarar(
            CodigoDoRetornoDoInep, 2026, HomologacaoDasInscricoesDeTeste.MotivoSemResultadoNoInep, enquadramento).Value!;
        return ProcessoComRegra(RegraDeHomologacaoDasInscricoes.Declarar(
            HomologacaoDasInscricoesDeTeste.ResultadoDaFase, [Alternativa(homologacao)]));
    }

    private static ProcessoSeletivo ProcessoComRegra(RegraDeHomologacaoDasInscricoes regra)
    {
        ProcessoSeletivo processo = ApoioDoEnemComCalculoLocal.ProcessoEnemLocal([OfertaAmpla(10, GrupoTecnologica)], comConfirmacaoDoInep: true);
        FaseCronograma original = processo.CronogramaFases.Single();
        FaseCronograma fase = FaseCronograma.Criar(
            ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(original.TipoFaseOrigemId, original.Codigo, OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(2, original.Inicio, original.Fim, UnidadesDeTeste.Ceps),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(formularioCodigo: HomologacaoDasInscricoesDeTeste.FormularioDoRecurso, comConfirmacaoDoInep: true) with { RegraDeHomologacao = regra },
            HomologacaoDasInscricoesDeTeste.BancasDaFaseQueHomologaComRecurso()).Value!;
        FormularioDeTeste.TrocarCronograma(processo, [FaseDeImportacao(), fase]).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        processo.DefinirItens([ApoioDoEnemComCalculoLocal.CampoDaEdicaoDoEnem()]).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([.. processo.Etapas, EtapaDaNotaDoEnem(processo.Etapas.Count + 1)], new([])).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static FaseCronograma FaseDeImportacao() => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: "IMPORTACAO_NOTAS_ENEM", origemData: OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, new DateTimeOffset(2025, 12, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2025, 12, 15, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], null),
        [BancasDeTeste.DaFase(TipoDeBanca.ImportacaoDasNotasDoInep)]).Value!;

    private static EtapaProcesso EtapaDaNotaDoEnem(int ordem)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa("Nota do ENEM", CaraterEtapa.Classificatoria, TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "NOTA_ENEM", "Nota do ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!, ordem, "IMPORTACAO_NOTAS_ENEM"),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        return etapa;
    }
}
