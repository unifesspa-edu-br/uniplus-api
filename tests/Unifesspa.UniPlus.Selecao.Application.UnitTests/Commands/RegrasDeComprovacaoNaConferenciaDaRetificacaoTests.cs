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
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RegrasDeComprovacaoNaConferenciaDaRetificacaoTests
{
    [Fact]
    public async Task Conferir_RegraAlterada_SomaRecusaAsDemaisAlteracoes()
    {
        CenarioDoCicloNovoNaConferencia cenario = CenarioDoCicloNovoNaConferencia.ComPreliminarAberto();
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        JsonObject documento = (JsonObject)JsonNode.Parse("""{"documentosExigidos":{"regrasDeComprovacao":[{"forma":"DOCUMENTO","exigenciaChave":"a"}]}}""")!;
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success(documento));
        ComparacaoComAVersaoBase comparacao = new(projecao, ServicosDoCongelamentoDeTeste.EsquemaVazio());
        ConferenciaDasCondicoesDaRetificacao conferencia = new(cenario.Servicos.DadosDaExecucao(), comparacao, cenario.Servicos.Portarias());
        RetificacaoPeloDocumento origem = OrigemComRegraAlterada(cenario.OrigemCom());
        CondicoesConferidas resultado = await conferencia.ConferirAsync(cenario.Processo, origem,
            new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
        resultado.Alteracoes.Select(static erro => erro.Field).Should().Contain("/documentosExigidos/regrasDeComprovacao/0");
        resultado.Alteracoes.Should().ContainSingle();
    }

    private static RetificacaoPeloDocumento OrigemComRegraAlterada(RetificacaoPeloDocumento origem)
    {
        RegraDeComprovacaoNoDocumento regra = new(0, FormaDeComprovacao.Documento, "b");
        DeclaracoesDoDocumento declaracoes = origem.Documento.Declaracoes with { Exigencias = new([], [regra]) };
        AlteracoesDoDocumento alteracoes = new([new("/documentosExigidos/regrasDeComprovacao", null, "exigenciaChave",
            "/documentosExigidos/regrasDeComprovacao/0/exigenciaChave", TipoDaAlteracao.CampoAlterado)]);
        return origem with { Documento = origem.Documento with { Declaracoes = declaracoes, Alteracoes = alteracoes } };
    }
}
