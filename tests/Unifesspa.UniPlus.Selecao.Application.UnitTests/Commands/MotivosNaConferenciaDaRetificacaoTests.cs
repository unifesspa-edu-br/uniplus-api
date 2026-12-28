namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class MotivosNaConferenciaDaRetificacaoTests
{
    [Fact]
    public async Task Conferir_MotivosAlterados_RecusaDepoisDasOutrasAlteracoes()
    {
        CenarioDoCicloNovoNaConferencia cenario = CenarioDoCicloNovoNaConferencia.ComPreliminarAberto();
        ConferenciaDasCondicoesDaRetificacao conferencia = Conferencia(cenario);
        RetificacaoPeloDocumento origem = OrigemComMotivos(cenario.OrigemCom());
        CondicoesConferidas resultado = await conferencia.ConferirAsync(cenario.Processo, origem,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.Alteracoes.Select(static erro => erro.Field).Should().Equal("/outro", "/motivosDeDecisao/3/justificativaDaInclusao", "/motivosDeDecisao/3/faseChave");
        resultado.Alteracoes.Select(static erro => erro.Error.Code).Should().Equal(RetificacaoErrorCodes.AlteracaoAindaNaoAceita, MotivoDeDecisaoErrorCodes.JustificativaObrigatoria, MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada);
    }

    [Fact]
    public async Task Conferir_RetiradaAntesDaAvaliacao_LevaMotivoQueSai()
    {
        CenarioDoCicloNovoNaConferencia cenario = CenarioDoCicloNovoNaConferencia.ComPreliminarAberto();
        CondicoesConferidas resultado = await Conferencia(cenario).ConferirAsync(cenario.Processo, OrigemComMotivos(cenario.OrigemCom()),
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.MotivosQueSaem.Should().ContainSingle().Which.Motivo.Codigo.Should().Be("A");
    }

    [Fact]
    public async Task Conferir_RetiradaComAvaliacaoIniciada_NaoLevaMotivoQueSai()
    {
        CenarioDoCicloNovoNaConferencia cenario = CenarioDoCicloNovoNaConferencia.ComPreliminarAberto();
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([], fasesProdutoras: [cenario.FaseDaBase.TipoFaseOrigemId]));
        CondicoesConferidas resultado = await Conferencia(cenario).ConferirAsync(cenario.Processo, OrigemComMotivos(cenario.OrigemCom()),
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.MotivosQueSaem.Should().BeEmpty();
        resultado.Alteracoes.Should().Contain(e => e.Error.Code == MotivoDeDecisaoErrorCodes.AvaliacaoIniciada);
    }

    [Fact]
    public async Task Aplicar_RetiradaDeMotivo_LevaIdentidadeNoDocumentoAplicado()
    {
        CenarioDoCicloNovoNaConferencia cenario = CenarioDoCicloNovoNaConferencia.ComPreliminarAberto();
        PrepararComparacaoComMotivoPublicado(cenario);
        RetificacaoPeloDocumento origem = OrigemComMotivos(cenario.OrigemCom());
        DocumentoDaRetificacao documento = origem.Documento with { Declaracoes = origem.Documento.Declaracoes with { MotivosDeDecisao = [] } };
        Result<DocumentoAplicado> resultado = await cenario.Servicos.Aplicacao().AplicarAsync(documento, origem.Base.VersaoVigente,
            cenario.Processo, new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None,
            origem.Base.VersaoReidratada.Value!.Configuracao);
        resultado.IsSuccess.Should().BeTrue();
        MotivoComLugar retirado = resultado.Value!.MotivosQueSaem.Should().ContainSingle().Subject;
        retirado.Motivo.Codigo.Should().Be("A");
        retirado.Lugar.TipoFaseOrigemId.Should().Be(cenario.FaseDaBase.TipoFaseOrigemId);
        retirado.Motivo.TipoDeDecisaoCodigo.Should().Be("HOMOLOGACAO_DAS_INSCRICOES");
    }

    private static void PrepararComparacaoComMotivoPublicado(CenarioDoCicloNovoNaConferencia cenario)
    {
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        JsonObject publicado = JsonNode.Parse("""{"motivosDeDecisao":[{"faseChave":"fase","tipoDeDecisaoCodigo":"HOMOLOGACAO_DAS_INSCRICOES","codigo":"A"}]}""")!.AsObject();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success(publicado));
        cenario.Servicos.Comparacao = new(projecao, ServicosDoCongelamentoDeTeste.EsquemaVazio());
    }

    private static ConferenciaDasCondicoesDaRetificacao Conferencia(CenarioDoCicloNovoNaConferencia cenario)
    {
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        JsonObject documento = JsonNode.Parse("""{"motivosDeDecisao":[{"faseChave":"fase","tipoDeDecisaoCodigo":"TIPO","codigo":"A","justificativaDaInclusao":"antes"}]}""")!.AsObject();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success(documento));
        return new(cenario.Servicos.DadosDaExecucao(), new(projecao, ServicosDoCongelamentoDeTeste.EsquemaVazio()), cenario.Servicos.Portarias());
    }

    private static RetificacaoPeloDocumento OrigemComMotivos(RetificacaoPeloDocumento origem)
    {
        DeclaracoesDoDocumento declaracoes = origem.Documento.Declaracoes with { MotivosDeDecisao = [new(3, "desconhecida", null, "TIPO", "B", null)] };
        AlteracoesDoDocumento alteracoes = new([
            new("/outro", null, "outro", "/outro", TipoDaAlteracao.CampoAlterado),
            new("/motivosDeDecisao", null, "motivosDeDecisao/0/codigo", "/motivosDeDecisao/0/codigo", TipoDaAlteracao.CampoAlterado)]);
        return origem with { Documento = origem.Documento with { Declaracoes = declaracoes, Alteracoes = alteracoes } };
    }
}
