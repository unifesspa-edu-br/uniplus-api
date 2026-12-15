namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConformidadeDasVersoesPublicadasTests
{
    [Fact]
    public async Task Handle_DadoNovoDaInscricaoCitadoNaHabilitacao_ItemPendente()
    {
        ProcessoSeletivo processo = ProcessosDoPainelDeConformidade.ComTodosOsItensObrigatorios();
        FaseCronograma habilitacao = FaseDeHabilitacao();
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, habilitacao], [], new([])).IsSuccess.Should().BeTrue();
        ConfiguracaoPublicada publicada = ConfiguracaoPublicadaDeTeste.DoProcesso(processo);
        processo.DefinirItens([Item("DADO_NOVO", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, habilitacao.Id, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao))
            .IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCitaDadoNovo()]).IsSuccess.Should().BeTrue();

        ConformidadeProcessoSeletivoDto resultado = await AvaliarAsync(processo, publicada, falhaNoHistorico: false);

        resultado.Itens.Should().ContainSingle(i => i.Codigo == "formulario_regra_cita_dado_conhecido").Which.Ok.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_HistoricoIlegivel_ItemDaVersaoPendente()
    {
        ProcessoSeletivo processo = ProcessosDoPainelDeConformidade.ComTodosOsItensObrigatorios();
        ConfiguracaoPublicada publicada = ConfiguracaoPublicadaDeTeste.DoProcesso(processo);

        ConformidadeProcessoSeletivoDto resultado = await AvaliarAsync(processo, publicada, falhaNoHistorico: true);

        resultado.Itens.Should().ContainSingle(i => i.Codigo == AvaliacaoDaConformidade.CodigoDaVersaoPublicadaIlegivel)
            .Which.Should().Match<ItemConformidadeDto>(i => !i.Ok && i.Mensagem.Contains("não é reconhecida", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Handle_HistoricoIlegivelComRegraDeOutroFormulario_ItemDaRegraPendente()
    {
        ProcessoSeletivo processo = ProcessoComCitacao(out _);
        ConformidadeProcessoSeletivoDto resultado = await AvaliarAsync(processo, ConfiguracaoPublicadaDeTeste.DoProcesso(processo), true);

        resultado.Itens.Should().ContainSingle(i => i.Codigo == "formulario_regra_cita_dado_conhecido").Which.Ok.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_HistoricoIlegivelComGatilhoDeOutroFormulario_ItemDosGatilhosPendente()
    {
        ProcessoSeletivo processo = ProcessoComCitacao(out FaseCronograma habilitacao);
        AdicionarExigencia(processo, habilitacao);
        ConformidadeProcessoSeletivoDto resultado = await AvaliarAsync(processo, ConfiguracaoPublicadaDeTeste.DoProcesso(processo), true);

        resultado.Itens.Should().ContainSingle(i => i.Codigo == AvaliacaoDaConformidade.CodigoDoItemDosGatilhos).Which.Ok.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_VersaoEHistoricoIlegiveis_UmItemComFalhaDoCodec()
    {
        ProcessoSeletivo processo = ProcessosDoPainelDeConformidade.ComTodosOsItensObrigatorios();
        ConformidadeProcessoSeletivoDto resultado = await AvaliarAsync(processo, ConfiguracaoPublicadaDeTeste.DoProcesso(processo), true, falhaNoCodec: true);

        resultado.Itens.Should().ContainSingle(i => i.Codigo == AvaliacaoDaConformidade.CodigoDaVersaoPublicadaIlegivel)
            .Which.Should().Match<ItemConformidadeDto>(i => !i.Ok && i.Mensagem == "Falha do codec");
    }

    [Fact]
    public async Task Handle_AntesDaPrimeiraPublicacaoComCitacao_ItensConformes()
    {
        ProcessoSeletivo processo = ProcessoComCitacao(out FaseCronograma habilitacao);
        AdicionarExigencia(processo, habilitacao);
        ConformidadeProcessoSeletivoDto resultado = await AvaliarAsync(processo, ConfiguracaoPublicadaDeTeste.DoProcesso(processo), false, semVersao: true);

        resultado.Itens.Should().ContainSingle(i => i.Codigo == "formulario_regra_cita_dado_conhecido").Which.Ok.Should().BeTrue();
        resultado.Itens.Should().ContainSingle(i => i.Codigo == AvaliacaoDaConformidade.CodigoDoItemDosGatilhos).Which.Ok.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_DadoPublicadoRemovido_ItemPendente()
    {
        ProcessoSeletivo processo = ProcessosDoPainelDeConformidade.ComTodosOsItensObrigatorios();
        processo.DefinirItens([Item("DADO_PUBLICADO", 0)]).IsSuccess.Should().BeTrue();
        ConfiguracaoPublicada publicada = ConfiguracaoPublicadaDeTeste.DoProcesso(processo);
        processo.DefinirItens([Item("DADO_SUBSTITUTO", 0)]).IsSuccess.Should().BeTrue();

        ConformidadeProcessoSeletivoDto resultado = await AvaliarAsync(processo, publicada, false);

        resultado.Itens.Should().ContainSingle(i => i.Codigo == "formulario_dado_ja_coletado_removido").Which.Ok.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_HistoricoIlegivel_ItemDoDadoRemovidoPendente()
    {
        ProcessoSeletivo processo = ProcessosDoPainelDeConformidade.ComTodosOsItensObrigatorios();
        ConformidadeProcessoSeletivoDto resultado = await AvaliarAsync(processo, ConfiguracaoPublicadaDeTeste.DoProcesso(processo), true);

        resultado.Itens.Should().ContainSingle(i => i.Codigo == "formulario_dado_ja_coletado_removido").Which.Ok.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_AntesDaPrimeiraPublicacao_ItemDoDadoRemovidoConforme()
    {
        ProcessoSeletivo processo = ProcessosDoPainelDeConformidade.ComTodosOsItensObrigatorios();
        ConformidadeProcessoSeletivoDto resultado = await AvaliarAsync(processo, ConfiguracaoPublicadaDeTeste.DoProcesso(processo), false, semVersao: true);

        resultado.Itens.Should().ContainSingle(i => i.Codigo == "formulario_dado_ja_coletado_removido").Which.Ok.Should().BeTrue();
    }

    private static ProcessoSeletivo ProcessoComCitacao(out FaseCronograma habilitacao)
    {
        ProcessoSeletivo processo = ProcessosDoPainelDeConformidade.ComTodosOsItensObrigatorios();
        habilitacao = FaseDeHabilitacao();
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, habilitacao], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Item("DADO_NOVO", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, habilitacao.Id, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao))
            .IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCitaDadoNovo()]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static void AdicionarExigencia(ProcessoSeletivo processo, FaseCronograma habilitacao)
    {
        CondicaoGatilho condicao = CondicaoGatilho.Criar(0, "DADO_NOVO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().NaFase(habilitacao.Id)
            .NoFormulario(PapelDoFormularioDeTeste.Habilitacao).Condicional([condicao]).Criar().Value!;
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]).IsSuccess.Should().BeTrue();
    }

    private static FaseCronograma FaseDeHabilitacao() => FaseCronograma.Criar(
        ChaveLocal.Criar("habilitacao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HABILITACAO", OrigemDataFase.NoEdital,
            agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1), UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([ProdutoDaFase.Criar("HABILITACAO", PapelDaPublicacaoPrevista.Definitivo)], null),
        bancasRequeridas: []).Value!;

    private static DadoColetado Item(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir();

    private static DadoColetado ItemQueCitaDadoNovo() => DadoColetadoDeTeste.Coletando("COMPROVANTE", 0)
        .ExibidoQuando(ExibicaoDeTeste.Quando("DADO_NOVO", Operador.Igual, true)).NaSecao(FormularioDeTeste.Secao).Construir();

    private static async Task<ConformidadeProcessoSeletivoDto> AvaliarAsync(
        ProcessoSeletivo processo, ConfiguracaoPublicada publicada, bool falhaNoHistorico, bool falhaNoCodec = false, bool semVersao = false)
    {
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(processo.Id,
            new DocumentoCongelado([1], "0.0.42", "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "sub", DateTimeOffset.UnixEpoch);
        IProcessoSeletivoRepository repositorio = ProcessosDoPainelDeConformidade.RepositorioDo(processo);
        repositorio.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(semVersao ? null : versao);
        repositorio.ObterVersoesAsync(processo.Id, Arg.Any<CancellationToken>()).Returns([versao]);
        IRegistroCodecsEnvelope codecs = Codecs(publicada, versao, falhaNoHistorico, falhaNoCodec);
        return (await new ServicosDoCongelamentoDeTeste().ComRepositorio(repositorio).ComCodecs(codecs)
            .ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(processo.Id))).Value!;
    }

    private static IRegistroCodecsEnvelope Codecs(ConfiguracaoPublicada publicada, VersaoConfiguracao versao, bool falhaNoHistorico, bool falhaNoCodec)
    {
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        codecs.LeAVersao(versao.SchemaVersion).Returns(!falhaNoHistorico);
        codecs.Reidratar(versao).Returns(falhaNoCodec ? Result<EnvelopeReidratado>.Failure(new DomainError("Codec.Falha", "Falha do codec")) : Result<EnvelopeReidratado>.Success(new EnvelopeReidratado(
            publicada, DadosEdital.Criar("001/2027", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(30), Guid.CreateVersion7()).Value!,
            new string('a', 64), "America/Sao_Paulo", null, null, new DadosDeCatalogoDaConfiguracaoPublicada())));
        return codecs;
    }
}
