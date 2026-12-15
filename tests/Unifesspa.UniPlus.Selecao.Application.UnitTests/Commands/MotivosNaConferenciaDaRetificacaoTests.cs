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
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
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
        resultado.Alteracoes.Select(static erro => erro.Field).Should().Equal("/outro", "/motivosDeDecisao", "/motivosDeDecisao/3/faseChave");
        resultado.Alteracoes.Select(static erro => erro.Error.Code).Should().Equal(RetificacaoErrorCodes.AlteracaoAindaNaoAceita, MotivoDeDecisaoErrorCodes.RetiradaAposPublicacao, MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada);
    }

    private static ConferenciaDasCondicoesDaRetificacao Conferencia(CenarioDoCicloNovoNaConferencia cenario)
    {
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        JsonObject documento = JsonNode.Parse("""{"motivosDeDecisao":[{"faseChave":"fase","tipoDeDecisaoCodigo":"TIPO","codigo":"A","justificativaDaInclusao":"antes"}]}""")!.AsObject();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success(documento));
        return new(cenario.Servicos.DadosDaExecucao(), new(projecao, ServicosDoCongelamentoDeTeste.EsquemaVazio()));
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
