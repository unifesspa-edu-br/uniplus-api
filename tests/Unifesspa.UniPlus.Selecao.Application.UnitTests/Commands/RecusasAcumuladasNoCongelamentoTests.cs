namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDeRecusaNoCongelamento;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

/// <summary>
/// O que a conferência da configuração acumula numa resposta só e o que ela deixa de avaliar: as recusas da configuração,
/// dos motivos e do edital saem juntas, na ordem da conferência; o anexo recusado e o período informado onde a fase o define não
/// impedem avaliar a conformidade legal, que lê só o período da fase; o dado que o catálogo não deixa coletar impede avaliar o
/// que leria o catálogo sobre ele; o fuso ausente é defeito do ambiente e recusa sozinho.
/// </summary>
public sealed class RecusasAcumuladasNoCongelamentoTests
{
    private const string PeriodoNaoInformavel = "ProcessoSeletivo.PeriodoInscricaoNaoInformavel";
    private static readonly DateTimeOffset InicioInformado = new(2026, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3));
    private static readonly DateTimeOffset FimInformado = new(2026, 2, 28, 23, 59, 59, TimeSpan.FromHours(-3));

    [Theory(DisplayName = "A regra ausente ou divergente acumula com as demais causas sem gravar a configuração")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegraDivergente_AcumulaSemGravar(bool existeNoCatalogo)
    {
        CenarioDeRecusaNoCongelamento cenario = Para(OperacaoQueCongela.Publicar).Com(DefeitoDoCongelamento.Motivos);
        ReferenciaRegra referencia = ConfigurarRegra(cenario, existeNoCatalogo);

        ConformidadeProcessoSeletivoDto painel = await cenario.Servicos.Avaliacao().AvaliarAsync(cenario.Processo, CancellationToken.None);
        (Result resposta, IEnumerable<object> eventos) = await cenario.ExecutarAsync();

        painel.Itens.Should().Contain(i => i.Codigo == "regra_citada_identificacao.algoritmoContagemPrazo" && !i.Ok);
        VerificarRecusaDaRegra(resposta, referencia);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
        cenario.AfirmarQueNaoTransitou();
    }

    [Theory(DisplayName = "Na retificação, a regra citada ausente do catálogo ou com hash divergente acumula com a proteção pendente, sem gravar nem emitir eventos")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetificacaoComRegraDivergente_AcumulaComAProtecaoPendente(bool existeNoCatalogo)
    {
        (Result controle, _) = await CenarioDeRetificacaoPublicada.Publicado().RetificarAsync();
        controle.IsSuccess.Should().BeTrue("com o catálogo que o processo cita, a retificação passa");

        CenarioDeRetificacaoPublicada alterado = CenarioDeRetificacaoPublicada.Publicado();
        alterado.ComTipoDaExigenciaPendente();
        alterado.Servicos.ComRegrasDeConsolidacao(existeNoCatalogo ? CatalogoComHashDivergente() : RegrasDeConsolidacaoDeTeste.Catalogo(RegrasDoCatalogoDeTeste.Ocupacao, RegrasDoCatalogoDeTeste.Quadro));
        (Result resposta, IEnumerable<object> eventos) = await alterado.RetificarAsync();

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal(
            ["ProcessoSeletivo.TipoDocumentoComProtecaoPendente", .. Enumerable.Repeat("ProcessoSeletivo.RegraCitadaNaoCorrespondeAoCatalogo", 7)]);
        eventos.Should().BeEmpty();
        await alterado.Servicos.NadaFoiGravadoAsync();
    }

    private static IRegraCatalogoReader CatalogoComHashDivergente()
    {
        IRegraCatalogoReader reader = Substitute.For<IRegraCatalogoReader>();
        reader.ObterAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(chamada => new[] { RegrasDoCatalogoDeTeste.Ocupacao, RegrasDoCatalogoDeTeste.Quadro }.FirstOrDefault(regra => regra.Codigo == chamada.ArgAt<string>(0))
                ?? RegrasDeConsolidacaoDeTeste.Regra(chamada.ArgAt<string>(0), """{"declaracao_alterada":true}""", chamada.ArgAt<string>(1)));

        return reader;
    }

    private static ReferenciaRegra ConfigurarRegra(CenarioDeRecusaNoCongelamento cenario, bool existeNoCatalogo)
    {
        RegraCatalogo regra = RegrasDeConsolidacaoDeTeste.CorrecaoIndependente;
        ReferenciaRegra referencia = ReferenciaRegra.De(regra.Codigo, regra.Versao, new string('a', 64));
        cenario.Servicos.RegrasDeConsolidacao.ObterAsync(regra.Codigo, regra.Versao, Arg.Any<CancellationToken>())
            .Returns(existeNoCatalogo ? regra : null);
        cenario.Processo.DefinirAlgoritmoContagemPrazo(referencia).IsSuccess.Should().BeTrue();
        return referencia;
    }

    private static void VerificarRecusaDaRegra(Result resposta, ReferenciaRegra referencia)
    {
        resposta.Errors.Select(static e => e.Error.Code).Should().ContainInOrder(
            "ProcessoSeletivo.RegraCitadaNaoCorrespondeAoCatalogo", CodigoDa(DefeitoDoCongelamento.Motivos));
        FieldError recusa = resposta.Errors.First(e => e.Error.Code == "ProcessoSeletivo.RegraCitadaNaoCorrespondeAoCatalogo");
        recusa.Field.Should().Be("/identificacao/algoritmoContagemPrazo");
        recusa.Error.Message.Should().NotContain(referencia.Codigo).And.NotContain(referencia.Hash);
    }

    [Fact(DisplayName = "A configuração, os motivos e o edital recusam numa resposta só, na ordem da conferência")]
    public async Task ConfiguracaoEditalEMotivos_SaemJuntosNaOrdemDosAssuntos()
    {
        CenarioDeRecusaNoCongelamento cenario = Para(OperacaoQueCongela.Publicar)
            .Com(DefeitoDoCongelamento.Motivos)
            .Com(DefeitoDoCongelamento.ConformidadeLegal)
            .Com(DefeitoDoCongelamento.Cronograma);

        (Result resposta, IEnumerable<object> eventos) = await cenario.ExecutarAsync();

        resposta.Errors.Select(static e => e.Error.Code).Should().ContainInOrder(
            CodigoDa(DefeitoDoCongelamento.Cronograma),
            CodigoDa(DefeitoDoCongelamento.Motivos),
            CodigoDa(DefeitoDoCongelamento.ConformidadeLegal));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
        cenario.AfirmarQueNaoTransitou();
    }

    [Fact(DisplayName = "O anexo recusado e o período informado onde a fase o define somam as recusas e não impedem avaliar a conformidade legal, que lê o período da fase")]
    public async Task AnexoRecusadoEPeriodoInformado_SomamComAConformidadeLegal()
    {
        CenarioDeRecusaNoCongelamento cenario = Para(OperacaoQueCongela.Publicar).Com(DefeitoDoCongelamento.ConformidadeLegal);

        DocumentoAPublicar pendente = CenarioDoDocumentoAPublicar.Pendente(cenario.Processo.Id);
        cenario.Servicos.ComDocumentos(DublesDoCongelamentoDeTeste.RepositorioDeDocumento(cenario.Processo.Id, pendente));
        (Result resposta, _) = await PublicarComPeriodoAsync(cenario);

        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, CodigoDa(DefeitoDoCongelamento.ConformidadeLegal)),
            ("anexos[0].documentoId", "AnexoDoEdital.NaoConfirmado"),
            ("periodoInscricaoInicio", PeriodoNaoInformavel),
            ("periodoInscricaoFim", PeriodoNaoInformavel));
        resposta.Error!.Code.Should().Be(CodigoDa(DefeitoDoCongelamento.ConformidadeLegal));
    }

    [Fact(DisplayName = "O dado coletado que o catálogo reclassificou recusa uma vez só, sem os valores, os eixos e a definição que leriam o catálogo sobre ele")]
    public async Task DadoNaoMaisDeclarado_RecusaSemAsConferenciasQueLeriamOCatalogo()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Dado reclassificado");
        processo.DefinirItens([ItemDaModalidade()]).IsSuccess.Should().BeTrue();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo)
            .ComCatalogoDeDados(CatalogoComAModalidadeDerivada());

        (Result resposta, IEnumerable<object> eventos) = await servicos.PublicarAsync(processo.Id);

        resposta.Errors.Select(static e => e.Error.Code).Should().Equal("ProcessoSeletivo.DadoColetadoNaoMaisDeclarado");
        eventos.Should().BeEmpty();
        await servicos.NadaFoiGravadoAsync();
    }

    [Theory(DisplayName = "O fuso institucional ausente recusa com erro único do ambiente, ainda que o catálogo também recuse, sem canonicalizar nem gravar")]
    [InlineData(OperacaoQueCongela.Publicar)]
    [InlineData(OperacaoQueCongela.Retificar)]
    public async Task FusoAusente_RecusaSozinho(OperacaoQueCongela operacao)
    {
        CenarioDeRecusaNoCongelamento cenario = Para(operacao).Com(DefeitoDoCongelamento.ProtecaoPendente);
        cenario.Com(DefeitoDoCongelamento.Anexos);
        DocumentoAPublicar pendente = CenarioDoDocumentoAPublicar.Pendente(cenario.Processo.Id);
        cenario.Servicos.ComDocumentos(DublesDoCongelamentoDeTeste.RepositorioDeDocumento(cenario.Processo.Id, pendente));
        cenario.Servicos.ComFusoDaConferencia(new ResolvedorFusoIndisponivelDeTeste());

        (Result resposta, IEnumerable<object> eventos) = await cenario.ExecutarAsync();

        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("ProcessoSeletivo.FusoInstitucionalNaoReconhecido");
        eventos.Should().BeEmpty();
        cenario.Servicos.Canonicalizer.ReceivedCalls().Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Publicar_CadastrosAnexoEPeriodoRecusados_AcumulaNaOrdem()
    {
        CenarioDeRecusaNoCongelamento cenario = Para(OperacaoQueCongela.Publicar)
            .Com(DefeitoDoCongelamento.ProtecaoPendente).Com(DefeitoDoCongelamento.UnidadeExcluida);
        DocumentoAPublicar pendente = CenarioDoDocumentoAPublicar.Pendente(cenario.Processo.Id);
        cenario.Servicos.ComDocumentos(DublesDoCongelamentoDeTeste.RepositorioDeDocumento(cenario.Processo.Id, pendente));
        (Result resposta, IEnumerable<object> eventos) = await PublicarComPeriodoAsync(cenario);
        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, CodigoDa(DefeitoDoCongelamento.ProtecaoPendente)),
            ("/cronograma/fases/0/unidadeResponsavelCodigo", CodigoDa(DefeitoDoCongelamento.UnidadeExcluida)),
            ("anexos[0].documentoId", "AnexoDoEdital.NaoConfirmado"),
            ("periodoInscricaoInicio", PeriodoNaoInformavel), ("periodoInscricaoFim", PeriodoNaoInformavel));
        resposta.Error!.Code.Should().Be(CodigoDa(DefeitoDoCongelamento.ProtecaoPendente));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
        cenario.AfirmarQueNaoTransitou();
    }

    [Fact]
    public async Task Retificar_CadastroEAnexoRecusados_AcumulaNaOrdem()
    {
        CenarioDeRecusaNoCongelamento cenario = Para(OperacaoQueCongela.Retificar)
            .Com(DefeitoDoCongelamento.UnidadeExcluida).Com(DefeitoDoCongelamento.Anexos);
        (Result resposta, IEnumerable<object> eventos) = await cenario.ExecutarAsync();
        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/unidadeResponsavelCodigo", CodigoDa(DefeitoDoCongelamento.UnidadeExcluida)),
            ("anexos[0].documentoId", "AnexoDoEdital.NaoEncontrado"));
        resposta.Error!.Code.Should().Be(CodigoDa(DefeitoDoCongelamento.UnidadeExcluida));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
        cenario.AfirmarQueNaoTransitou();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_CadastroEPeriodoRecusados_AcumulaDepoisDosAnexos(bool comAnexo)
    {
        CenarioDeRecusaNoCongelamento cenario = Para(OperacaoQueCongela.Retificar).Com(DefeitoDoCongelamento.UnidadeExcluida);
        AnexoSolicitadoDoEdital[]? anexos = comAnexo ? [new(Guid.CreateVersion7(), "Anexo")] : null;
        EditalDeclarado edital = new("001/2026-R1", InicioInformado, FimInformado, Guid.CreateVersion7(), anexos);
        (Result resposta, IEnumerable<object> eventos) = await cenario.Servicos.RetificarAsync(
            new RetificarProcessoSeletivoCommand(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, ConfiguracaoDeTeste.SemMudancas, "Correção do prazo", edital, NovoAto()));
        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            [("/cronograma/fases/0/unidadeResponsavelCodigo", CodigoDa(DefeitoDoCongelamento.UnidadeExcluida)),
             .. comAnexo ? new[] { ("anexos[0].documentoId", "AnexoDoEdital.NaoEncontrado") } : Array.Empty<(string, string)>(),
             ("periodoInscricaoInicio", PeriodoNaoInformavel), ("periodoInscricaoFim", PeriodoNaoInformavel)]);
        resposta.Error!.Code.Should().Be(CodigoDa(DefeitoDoCongelamento.UnidadeExcluida));
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
        cenario.AfirmarQueNaoTransitou();
    }

    private static Task<(Result resposta, IEnumerable<object> eventos)> PublicarComPeriodoAsync(CenarioDeRecusaNoCongelamento cenario) =>
        cenario.Servicos.PublicarAsync(new PublicarProcessoSeletivoCommand(
            cenario.Processo.Id, "001/2026", InicioInformado, FimInformado, DocumentoEditalId: Guid.CreateVersion7(), Ato: NovoAto()));

    private static IDadoCandidatoReader CatalogoComAModalidadeDerivada()
    {
        DadoCandidatoView modalidade = new(
            Id: Guid.CreateVersion7(), Codigo: "MODALIDADE", Nome: "Modalidade de concorrência", Descricao: "Descrição do dado.",
            Dominio: CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), Origem: CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Cardinalidade: CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), ValoresDominio: null, PontoResolucao: "INSCRICAO",
            Binding: "REGRA_DE_CALCULO:MODALIDADE", ValoresDominioDeclarados: null, FonteValores: CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Modalidade), Ativo: true,
            ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)),
            FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
        { Dependencias = [] };
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[modalidade]));

        return catalogo;
    }

    private static DadoColetado ItemDaModalidade() =>
        DadoColetadoDeTeste.Coletando("MODALIDADE", 0)
            .ComRotulo("Modalidade")
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .Construir();
}
