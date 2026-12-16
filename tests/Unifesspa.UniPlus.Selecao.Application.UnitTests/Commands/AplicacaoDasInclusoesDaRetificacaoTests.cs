namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AplicacaoDasInclusoesDaRetificacaoTests
{
    [Fact]
    public async Task AplicarAsync_TrocaDeMotivoNaMesmaPosicao_LeNovoERetiraPublicado()
    {
        CenarioDoRascunho cadastros = new();
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        string fase = processo.CronogramaFases.Single().Chave.Valor;
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        ConfiguracaoPublicada publicada = DivulgacaoDeTeste.ConfiguracaoDe(processo);
        PrepararMotivoNovo(cadastros);
        DocumentoDaRetificacao documento = DocumentoComMotivoNovo(fase);
        AplicacaoDoDocumentoDaRetificacao servico = ServicoComMotivoPublicado(cadastros, fase);

        Result<DocumentoAplicado> resultado = await servico.AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None, publicada);

        VerificarTrocaDeMotivo(resultado);
        await cadastros.Motivos.Received(1).ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<(string Codigo, string? Complemento)>>(), Arg.Any<CancellationToken>());
    }

    private static void VerificarTrocaDeMotivo(Result<DocumentoAplicado> resultado)
    {
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.MotivosNovos.Should().ContainSingle().Which.Escolhido.Codigo.Valor.Should().Be("B");
        resultado.Value.MotivosQueSaem.Should().ContainSingle().Which.Motivo.Codigo.Should().Be("A");
    }

    private static void PrepararMotivoNovo(CenarioDoRascunho cadastros)
    {
        MotivoDeDecisao novo = MotivoDeDecisao.Criar(new CamposDoMotivo("HOMOLOGACAO_DAS_INSCRICOES", "B", "Novo", null, SentidoDoMotivo.Desfavoravel)).Value!;
        cadastros.Motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([novo]);
    }

    private static DocumentoDaRetificacao DocumentoComMotivoNovo(string fase)
    {
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), [])
        { MotivosDeDecisao = [new(0, fase, null, "HOMOLOGACAO_DAS_INSCRICOES", "B", "Justificativa")] };
        AlteracoesDoDocumento alteracoes = new([new("/motivosDeDecisao", null, "codigo", "/motivosDeDecisao/0/codigo", TipoDaAlteracao.CampoAlterado)]);
        return new(alteracoes, new([], []), declaracoes, new JsonObject());
    }

    private static AplicacaoDoDocumentoDaRetificacao ServicoComMotivoPublicado(CenarioDoRascunho cadastros, string fase)
    {
        JsonObject baseDoDocumento = new()
        {
            ["motivosDeDecisao"] = new JsonArray(new JsonObject
            { ["faseChave"] = fase, ["tipoDeDecisaoCodigo"] = "HOMOLOGACAO_DAS_INSCRICOES", ["codigo"] = "A" })
        };
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(_ => Result<JsonObject>.Success((JsonObject)baseDoDocumento.DeepClone()));
        ComparacaoComAVersaoBase comparacao = new(projecao, ServicosDoCongelamentoDeTeste.EsquemaVazio());
        return new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados),
            new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>()), comparacao), comparacao);
    }

    [Fact]
    public async Task AplicarAsync_InclusaoEExigenciaRecusadas_ConsultaUmaVezEReuneAsCausas()
    {
        CenarioDoRascunho cadastros = new();
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        VersaoConfiguracao versaoBase = PublicacaoDeTeste.Publicar(processo);
        DocumentoDaRetificacao documento = Documento();
        Result<DocumentoAplicado> resultado = await Servico(cadastros).AplicarAsync(documento, versaoBase, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain("/cronograma/fases/3/tipoFaseCodigo");
        resultado.Value.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().Contain("/documentosExigidos/exigencias/2/tipoDocumentoCodigo");
        await cadastros.TiposFase.Received(1).ListarVivasPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
        await cadastros.TiposDeDocumento.Received(1).ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AplicarAsync_InclusaoSemMudancaNasExigencias_NaoConsultaTiposDeDocumento()
    {
        CenarioDoRascunho cadastros = CadastrosParaFase();
        ProcessoSeletivo processo = ProcessoComExigencia();
        Guid id = processo.DocumentosExigidos.Single().Id;
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        DocumentoDaRetificacao documento = DocumentoComFase(processo.DocumentosExigidos.Single().Chave.Valor);
        Result<DocumentoAplicado> resultado = await Servico(cadastros).AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Origem.PartesRecusadas.Should().BeEmpty();
        processo.CronogramaFases.Should().Contain(f => f.Chave.Valor == "nova_fase");
        processo.DocumentosExigidos.Single().Id.Should().Be(id);
        await cadastros.TiposDeDocumento.DidNotReceiveWithAnyArgs().ListarVivosPorCodigosAsync(default!, default);
    }

    [Fact]
    public async Task AplicarAsync_SemInclusaoESemExigencia_PreservaConfiguracao()
    {
        CenarioDoRascunho cadastros = new();
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        Guid fase = processo.CronogramaFases.Single().Id;
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        DocumentoDaRetificacao documento = new(AlteracoesDoDocumento.Nenhuma, new([], []),
            DeclaracoesDoDocumentoLidas.De(new JsonObject()), new JsonObject());
        Result<DocumentoAplicado> resultado = await Servico(cadastros).AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        processo.CronogramaFases.Single().Id.Should().Be(fase);
        processo.DocumentosExigidos.Should().BeEmpty();
        await cadastros.TiposDeDocumento.DidNotReceiveWithAnyArgs().ListarVivosPorCodigosAsync(default!, default);
    }

    [Fact]
    public async Task AplicarAsync_BancaRecusada_ReuneOrigemDaRecusa()
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        FaseCronograma fase = processo.CronogramaFases.Single();
        DocumentoDaRetificacao documento = DocumentoComBancaRecusada(fase);
        CenarioDoRascunho cadastros = new();
        CadastrosDasVagasDoRascunhoDeTeste.CadastrarModalidades(cadastros, [CadastrosVivos.Modalidade("AC")]);
        Result<DocumentoAplicado> resultado = await Servico(cadastros).AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Origem.PartesRecusadas.Select(p => p.Causa.Field).Should().ContainSingle()
            .Which.Should().Be("/cronograma/fases/0/bancasRequeridas/0/tipoBancaCodigo");
        fase.BancasRequeridas.Should().NotContain(b => b.Chave.Valor == "nova");
    }

    private static DocumentoDaRetificacao DocumentoComBancaRecusada(FaseCronograma fase)
    {
        BancaNoDocumento recusada = new(0, "nova", "AUSENTE", [], null, ModalidadesDaConvocacao: ["AC"]);
        BancaNoDocumento[] mantidas = [.. fase.BancasRequeridas.Select((b, i) => new BancaNoDocumento(i + 1, b.Chave.Valor, "MANTIDA", [], null))];
        FaseNoDocumento faseNoDocumento = new(0, fase.Chave.Valor, new("TIPO", null), new(null, null), new([], null, null), [recusada, .. mantidas], null);
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), [faseNoDocumento]);
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", "nova", "bancasRequeridas", "/cronograma/fases/0/bancasRequeridas/0", TipoDaAlteracao.ParteIncluida)]);
        return new(alteracoes, new([], []), declaracoes, new JsonObject());
    }

    private static CenarioDoRascunho CadastrosParaFase()
    {
        CenarioDoRascunho cadastros = new();
        cadastros.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, false, false, null, false, false, false, "NO_EDITAL")]);
        return cadastros;
    }

    private static ProcessoSeletivo ProcessoComExigencia()
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().NaFase(processo.CronogramaFases.Single().Id)
            .ComBasesLegais([DocumentoExigidoBaseLegal.Criar("Norma institucional", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!]).Criar().Value!;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static DocumentoDaRetificacao DocumentoComFase(string chave)
    {
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null),
            [new(3, "nova_fase", new("NOVA", "CEPS"), new(null, null), new([], null, null), [], null)])
        { Exigencias = new([new(2, chave, "AUSENTE", null, null, null)], []) };
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", "nova_fase", null, "/cronograma/fases/3", TipoDaAlteracao.ParteIncluida)]);
        return new(alteracoes, new([], []), declaracoes, new JsonObject());
    }

    [Fact]
    public async Task AplicarAsync_ExigenciaParaEtapaNova_ConsultaUmaVezEResolveEtapa()
    {
        CenarioDoRascunho cadastros = CadastrosParaEtapa();
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        DocumentoDaRetificacao documento = DocumentoComEtapa(processo.CronogramaFases.Single().Chave.Valor);
        Result<DocumentoAplicado> resultado = await Servico(cadastros).AplicarAsync(documento, versao, processo,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Origem.PartesRecusadas.Should().BeEmpty();
        processo.DocumentosExigidos.Single().ExigidoNaEtapaId.Should().Be(processo.Etapas.Single(e => e.Chave.Valor == "nova_etapa").Id);
        await cadastros.TiposDeDocumento.Received(1).ListarVivosPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    private static CenarioDoRascunho CadastrosParaEtapa()
    {
        CenarioDoRascunho cadastros = new();
        cadastros.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(CadastrosVivos.DadosDeModalidade()));
        cadastros.TiposDeEtapa.ListarAtivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoEtapaView(Guid.CreateVersion7(), "PROVA", "Prova", null, new AvaliacaoDasEtapasView(true, true, false, false, []))]);
        cadastros.TiposDeDocumento.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs([CadastrosVivos.TipoDocumento("LAUDO_MEDICO")]);
        return cadastros;
    }

    private static DocumentoDaRetificacao DocumentoComEtapa(string fase)
    {
        EtapaNoDocumento etapa = new(0, "nova_etapa", new("Prova", "PROVA", fase, CaraterEtapa.Classificatoria, 1m, null),
            new(null, FormaDeAvaliacao.Objetiva, 10m, null, [], []), new(null, null), [])
        { CondicaoDoPublico = [[new("MODALIDADE", "IGUAL", System.Text.Json.JsonSerializer.SerializeToElement("AC"))]] };
        ExigenciaNoDocumento exigencia = new(0, "nova_exigencia", "LAUDO_MEDICO", fase, "nova_etapa", "INSCRICAO")
        { Aplicabilidade = Aplicabilidade.Geral, Obrigatorio = true, FormatosPermitidos = new(true, []) };
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), [])
        { Etapas = [etapa], Exigencias = new([exigencia], [new(0, FormaDeComprovacao.Documento, "nova_exigencia")]) };
        AlteracoesDoDocumento alteracoes = new([new("/etapas", "nova_etapa", null, "/etapas/0", TipoDaAlteracao.ParteIncluida),
            new("/documentosExigidos", null, "campo", "/documentosExigidos", TipoDaAlteracao.CampoAlterado)]);
        return new(alteracoes, new([], []), declaracoes, new JsonObject());
    }

    private static DocumentoDaRetificacao Documento()
    {
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null),
            [new(3, "nova_fase", new("AUSENTE", null), new(null, null), new([], null, null), [], null)])
        { Exigencias = new([new(2, "nova_exigencia", "AUSENTE", null, null, null)], []) };
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", "nova_fase", null, "/cronograma/fases/3", TipoDaAlteracao.ParteIncluida), new("/documentosExigidos", null, "campo", "/documentosExigidos", TipoDaAlteracao.CampoAlterado)]);
        return new(alteracoes, new([], []), declaracoes, new JsonObject());
    }

    private static AplicacaoDoDocumentoDaRetificacao Servico(CenarioDoRascunho cadastros)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterVersoesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), ServicosDoCongelamentoDeTeste.EsquemaVazio());
        return new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados),
            new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(repositorio, Substitute.For<IRegistroCodecsEnvelope>()), comparacao), comparacao);
    }
}
