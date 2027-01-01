namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class PublicarProcessoSeletivoCommandHandlerTests
{
    private static readonly DateOnly DataDaReferencia = new(2026, 1, 31);

    [Fact(DisplayName = "A publicação entrega ao canonicalizador a data resolvida do dado citado só no enquadramento da homologação")]
    public async Task Handle_EnquadramentoPorFaixaEtariaComData_EntregaADataAoCanonicalizador()
    {
        ProcessoSeletivo processo = ProcessoComEnquadramentoPorFaixaEtaria();
        processo.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.DataEspecifica, DataDaReferencia, null).Value!).IsSuccess.Should().BeTrue();
        EntradaCanonicalizacao? entrada = null;
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo, e => entrada = e);
        CatalogoComFaixaEtaria(mocks);

        (Result resposta, _) = await HandleAsync(mocks, processo, documento);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        entrada!.DatasDeReferenciaDosDados.Should().ContainSingle().Which.Should().Be(
            new DatasDeReferenciaDosDados.DataDoDado("FAIXA_ETARIA", DataDaReferencia, null));
    }

    [Fact(DisplayName = "Sem a data de referência, a publicação recusa só pela referência temporal ausente")]
    public async Task Handle_EnquadramentoPorFaixaEtariaSemData_RecusaSoPelaReferenciaAusente()
    {
        ProcessoSeletivo processo = ProcessoComEnquadramentoPorFaixaEtaria();
        EntradaCanonicalizacao? entrada = null;
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo, e => entrada = e);
        CatalogoComFaixaEtaria(mocks);

        (Result resposta, _) = await HandleAsync(mocks, processo, documento);

        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("ProcessoSeletivo.ReferenciaTemporalDadosAusente");
        mocks.Canonicalizer.DidNotReceiveWithAnyArgs().Canonicalizar(default!);
        entrada.Should().BeNull();
    }

    private static void CatalogoComFaixaEtaria(Mocks mocks) =>
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[DadoFaixaEtaria(), DadoEdicoesDoEnem()]));

    private static DadoCandidatoView DadoEdicoesDoEnem() => new(
        Id: Guid.CreateVersion7(),
        Codigo: "EDICOES_DO_ENEM",
        Nome: "Edições do ENEM",
        Descricao: "Descrição do dado.",
        Dominio: CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao),
        Origem: CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado),
        Cardinalidade: CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores),
        ValoresDominio: null,
        PontoResolucao: "INSCRICAO",
        Binding: "CAMPO_FORMULARIO:EDICOES_DO_ENEM",
        ValoresDominioDeclarados: null, FonteValores: CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso), Ativo: true,
        ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")),
        HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)),
        FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    private static DadoCandidatoView DadoFaixaEtaria() => new(
        Id: Guid.CreateVersion7(),
        Codigo: "FAIXA_ETARIA",
        Nome: "Faixa etária",
        Descricao: "Descrição do dado.",
        Dominio: CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Numerico),
        Origem: CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado),
        Cardinalidade: CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        ValoresDominio: null,
        PontoResolucao: "INSCRICAO",
        Binding: "ATRIBUTO_CANDIDATO:FAIXA_ETARIA",
        ValoresDominioDeclarados: null, FonteValores: null, Ativo: true,
        ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")),
        HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)),
        FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = ["DATA_NASCIMENTO"] };

    private static ProcessoSeletivo ProcessoComEnquadramentoPorFaixaEtaria()
    {
        RegraDeHomologacaoDasInscricoes regra = RegraComFaixaEtaria();
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Referência Temporal", regra, out _);
        processo.DefinirClassificacao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem()).IsSuccess.Should().BeTrue();
        processo.DefinirDistribuicaoVagas(
            [ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia(grupoAreaEnem: ("SAUDE_E_BIOLOGICAS", "Saúde e Biológicas"))],
            DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        FormularioDeTeste.TrocarCronograma(processo, [FaseDeInscricao(), FaseDeImportacaoDoEnem(), FaseDaHomologacao(processo, regra)]).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        processo.DefinirItens([FormularioDeTeste.CampoDaEdicaoDoEnem(1)]).IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesDoDado("EDICOES_DO_ENEM", [new(0, "2026", "2026")], null, 1, new(true, true, [], "Edições do ENEM"), CatalogoDeLeiautesDoInep.Padrao).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([.. processo.Etapas, EtapaDaNotaDoEnem(processo.Etapas.Count + 1)], new([])).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static RegraDeHomologacaoDasInscricoes RegraComFaixaEtaria()
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("FAIXA_ETARIA", Operador.MaiorIgual, JsonSerializer.SerializeToElement(60)).Value!;
        PredicadoDnf enquadramento = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        CondicaoDeHomologacao homologacao = CondicaoDeHomologacao.Declarar(
            HomologacaoDasInscricoesDeTeste.CodigoDaConfirmacaoDoInep, 2026, HomologacaoDasInscricoesDeTeste.MotivoSemResultadoNoInep, enquadramento).Value!;
        return RegraDeHomologacaoDasInscricoes.Declarar(
            HomologacaoDasInscricoesDeTeste.ResultadoDaFase, [AlternativaDeCondicoes.Declarar([homologacao]).Value!]);
    }

    private static FaseCronograma FaseDeInscricao() => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: "INSCRICAO", origemData: OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, new DateTimeOffset(2025, 11, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2025, 11, 30, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], null),
        bancasRequeridas: []).Value!;

    private static FaseCronograma FaseDeImportacaoDoEnem() => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(origemId: Guid.CreateVersion7(), codigo: "IMPORTACAO_NOTAS_ENEM", origemData: OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, new DateTimeOffset(2025, 12, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2025, 12, 15, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], null),
        [BancasDeTeste.DaFase(TipoDeBanca.ImportacaoDasNotasDoInep)]).Value!;

    private static FaseCronograma FaseDaHomologacao(ProcessoSeletivo processo, RegraDeHomologacaoDasInscricoes regra)
    {
        FaseCronograma original = processo.CronogramaFases.Single();
        return FaseCronograma.Criar(
            ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(origemId: original.TipoFaseOrigemId, codigo: original.Codigo, origemData: OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(3, original.Inicio, original.Fim, UnidadesDeTeste.Ceps),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(
                prazoDoCatalogo: RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(),
                procedimentoDoCatalogo: RegrasDoCatalogoDeTeste.Recorrecao.Referencia())
            with
            { RegraDeHomologacao = regra },
            [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()]).Value!;
    }

    private static EtapaProcesso EtapaDaNotaDoEnem(int ordem)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa("Nota do ENEM", CaraterEtapa.Classificatoria, TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "NOTA_ENEM", "Nota do ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!, ordem, "IMPORTACAO_NOTAS_ENEM"),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, null, null, null, null, null)).Value!;
        etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        return etapa;
    }
}
