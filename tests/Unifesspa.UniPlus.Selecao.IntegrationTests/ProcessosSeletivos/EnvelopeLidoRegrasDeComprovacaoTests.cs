namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoEnvelopeCodec;

public sealed class EnvelopeLidoRegrasDeComprovacaoTests
{
    [Fact(DisplayName = "Round-trip 1.3 — reidratar e recanonicalizar o processo de referência (exigência documental rica + definicoesDosDados) reproduz os bytes")]
    public void Reidratar_ProcessoDeReferencia_ReproduzOsBytes()
    {
        ProcessoSeletivo processo = EnvelopeDeReferencia.ProcessoDeReferencia(comBancasExigidasNaPublicacao: true);
        EntradaCanonicalizacao entrada = EntradaDeReferencia(processo);
        SnapshotCanonico congelado = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        ConferirSchemaCorrente(congelado);
        VersaoConfiguracao v1 = Publicado(processo, entrada, congelado, "user-conta-123");
        FidelidadeDoEnvelopeDeTeste.Conferir(processo, v1, congelado);
    }

    private static EntradaCanonicalizacao EntradaDeReferencia(ProcessoSeletivo processo) =>
        new(
            processo, EnvelopeDeReferencia.DadosDeReferencia(), EnvelopeDeReferencia.HashFixo,
            FusoInstitucional.ZoneId,
            null, null, new DadosDeCatalogoDaConfiguracaoPublicada(
            MetadadosDadosCongelados: EnvelopeDeReferencia.MetadadosDadosDeReferencia(),
            ValoresSelecionaveisCongelados: EnvelopeDeReferencia.ValoresSelecionaveisDeReferencia(),
            TiposDeAtoCongelados: TiposDeAtoCongeladosDeTeste.Dos(processo),
            DadosDerivadosCongelados: DadosDerivadosCongeladosDeTeste.Padrao));
    [Fact(DisplayName = "As regras de quantidade mínima, cardinalidade e repetição preservam o envelope")]
    public void Reidratar_RegrasComGrupoCardinalidadeERepeticao_ReproduzOsBytes()
    {
        (ProcessoSeletivo processo, FaseCronograma fase) = ProcessoDeInscricao("PS Regras de Comprovação");
        DocumentoExigido comprovanteRenda = ComprovanteDeRendaComModelo(fase);
        DefinirRegrasDeComprovacao(processo, fase, comprovanteRenda);
        EntradaCanonicalizacao entrada = EntradaDasRegras(processo);
        SnapshotCanonico congelado = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        ConferirSchemaCorrente(congelado);
        VersaoConfiguracao v1 = Publicado(processo, entrada, congelado, "user-conta-regras");
        EnvelopeReidratado reidratado = FidelidadeDoEnvelopeDeTeste.Conferir(processo, v1, congelado);
        ConferirQueOModeloDaExigenciaSobreviveuAoDecoder(reidratado, comprovanteRenda);
        ConferirRegrasRecarregadas(ProcessoDoGrafoLidoDeTeste.Criar(processo, reidratado.Configuracao));
    }

    private static void DefinirRegrasDeComprovacao(ProcessoSeletivo processo, FaseCronograma fase, DocumentoExigido comprovanteRenda)
    {
        DefinirGrupoDeComposicaoFamiliar(processo);
        processo.DefinirDocumentosExigidos([GrupoDeQuantidadeMinimaDeRgERenda(fase, comprovanteRenda)])
            .IsSuccess.Should().BeTrue();
    }

    private static EntradaCanonicalizacao EntradaDasRegras(ProcessoSeletivo processo) =>
        new(
            processo, DadosDeEditalDoEnvelope(), "2222222222222222222222222222222222222222222222222222222222222222", FusoInstitucional.ZoneId,
            null, null, new DadosDeCatalogoDaConfiguracaoPublicada(ValoresSelecionaveisCongelados: CatalogoDoConjuntoBasico.ComValoresCongelados(),
            TiposDeAtoCongelados: TiposDeAtoCongeladosDeTeste.Dos(processo), DadosDerivadosCongelados: DadosDerivadosCongeladosDeTeste.Padrao));
    private static DocumentoExigido DocumentoDeRgSemObrigatoriedade(FaseCronograma fase) =>
        DocumentoExigido.Criar(
            Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("exigencia_rg").Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "RG", "Documento de identidade", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(fase.Id, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
                new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
                new IndeferimentoDoDocumento(false, null, []),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!),
                null)).Value!;
    private static DocumentoExigido ComprovanteDeRendaComModelo(FaseCronograma fase) =>
        DocumentoExigido.Criar(
            Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("exigencia_comprovante_renda").Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "COMPROVANTE_RENDA", "Comprovante de renda", "SOCIOECONOMICO", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(fase.Id, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
                new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
                new IndeferimentoDoDocumento(false, null, []),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!, modelo: new ModeloDaExigencia(Guid.CreateVersion7(), "Declaração de renda.docx", FormatoDeDocumento.Docx, new string('e', 64))),
                null)).Value!;

    private static void DefinirGrupoDeComposicaoFamiliar(ProcessoSeletivo processo) =>
        processo.DefinirItens([], grupos:
        [
            GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", 0)
                .ComOcorrencias(1, 10)
                .ComObrigatoriedade(Obrigatoriedade.Sempre)
                .ComCampos(DadoColetadoDeTeste.Coletando("SEM_RENDA_MEMBRO_FAMILIA", 0).ComRotulo("Sem renda").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir())
                .Construir(),
        ]).IsSuccess.Should().BeTrue();

    private static RegraDeComprovacao GrupoDeQuantidadeMinimaDeRgERenda(FaseCronograma fase, DocumentoExigido comprovanteRenda)
    {
        RegraDeComprovacao regraDeRg = RegraDeComprovacao.CriarRegraDeDocumento(
            DocumentoDeRgSemObrigatoriedade(fase), 0, quantidadeMinima: 3, criterioDeDistincao: CriterioDeDistincaoDasApresentacoes.CompetenciaMensal,
            dataReferencia: new DateOnly(2026, 3, 31)).Value!;
        RegraDeComprovacao regraDeRenda = RegraDeComprovacao.CriarRegraDeDocumento(
            comprovanteRenda, 1, grupoDoFormularioParaRepeticao: "COMPOSICAO_FAMILIAR").Value!;
        BaseLegalDaComprovacao baseLegalDoGrupo = BaseLegalDaComprovacao.Criar(
            "Res. Unifesspa 532/2021, art. 12", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, "Norma interna").Value!;
        return RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, "ELIMINA_DO_PROCESSO"), 0, [baseLegalDoGrupo], [regraDeRg, regraDeRenda]).Value!;
    }
    private static void ConferirQueOModeloDaExigenciaSobreviveuAoDecoder(
        EnvelopeReidratado reidratado, DocumentoExigido comprovanteRenda) =>
        reidratado.Configuracao.Exigencias.DocumentosExigidos.Single(static d => d.TipoDocumentoCodigo == "COMPROVANTE_RENDA").Modelo
            .Should().Be(comprovanteRenda.Modelo);

    private static void ConferirRegrasRecarregadas(ProcessoSeletivo processo)
    {
        RegraDeComprovacao regraSemGrupo = processo.RegrasDeComprovacaoSemGrupo.Should().ContainSingle().Which;
        regraSemGrupo.Forma.Should().Be(FormaDeComprovacao.QuantidadeMinimaDeItens);
        regraSemGrupo.ConsequenciaDoDescumprimento.Should().Be(Unifesspa.UniPlus.Regras.Enums.ConsequenciaDoDescumprimento.EliminaDoProcesso);
        regraSemGrupo.BasesLegais.Should().ContainSingle().Which.Referencia.Should().Be("Res. Unifesspa 532/2021, art. 12");
        regraSemGrupo.Itens.Should().HaveCount(2);
        ConferirRegraDeRgRecarregada(regraSemGrupo.Itens.Should().ContainSingle(static f => f.Distincao != null).Which);
        ConferirRegraDeRendaRecarregada(regraSemGrupo.Itens.Should().ContainSingle(static f => f.GrupoDoFormularioParaRepeticao != null).Which);
    }

    private static void ConferirRegraDeRgRecarregada(RegraDeComprovacao regraDeDocumento)
    {
        regraDeDocumento.QuantidadeMinima.Should().Be(3);
        regraDeDocumento.Distincao!.Criterio.Should().Be(CriterioDeDistincaoDasApresentacoes.CompetenciaMensal);
        regraDeDocumento.Distincao!.DataReferencia.Should().Be(new DateOnly(2026, 3, 31));
        regraDeDocumento.DocumentoExigido.Should().NotBeNull();
        regraDeDocumento.DocumentoExigido!.TipoDocumentoCodigo.Should().Be("RG");
    }

    private static void ConferirRegraDeRendaRecarregada(RegraDeComprovacao regraDeDocumento)
    {
        regraDeDocumento.GrupoDoFormularioParaRepeticao.Should().Be("COMPOSICAO_FAMILIAR");
        regraDeDocumento.DocumentoExigido.Should().NotBeNull();
        regraDeDocumento.DocumentoExigido!.TipoDocumentoCodigo.Should().Be("COMPROVANTE_RENDA");
    }
}
