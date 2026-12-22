namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O processo já publicado sem pedir documento a quem tem vínculo ativo de graduação passa a pedir na retificação,
/// e a versão nova guarda de onde o dado vem.
/// </summary>
public sealed class VinculoComAUnifesspaNaRetificacaoTests
{
    private const string Chave = "cancelamento_do_vinculo";

    [Fact(DisplayName = "A retificação inclui a exigência da habilitação condicionada ao vínculo ativo")]
    public async Task Retificar_IncluiExigenciaPeloVinculo_AceitaEPublicaAVersaoNova()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComHabilitacao();
        VersaoConfiguracao? versao = null;
        cenario.Servicos.Repositorio.AdicionarVersaoConfiguracaoAsync(Arg.Do<VersaoConfiguracao>(v => versao = v), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        Result resultado = await cenario.RetificarAsync(ComExigenciaPeloVinculo(cenario, naHabilitacao: true));

        resultado.IsSuccess.Should().BeTrue(Erros(resultado));
        versao!.NumeroVersao.Should().Be(2);
        ConferirVersaoPublicada(versao);
    }

    [Fact(DisplayName = "A retificação não inclui a mesma condição em exigência de fase anterior à habilitação")]
    public async Task Retificar_ExigenciaDeFaseAnterior_RecusaSemGravar()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComHabilitacao();

        Result resultado = await cenario.RetificarAsync(ComExigenciaPeloVinculo(cenario, naHabilitacao: false));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/documentosExigidos/exigencias/1/condicoes/0/0/codigoDoDado", "ProcessoSeletivo.DadoConhecidoEmFasePosterior"));
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private static CenarioDasExigenciasNaRetificacao CenarioComHabilitacao()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(preparar: VinculoComAUnifesspaDeTeste.AcrescentarHabilitacao);
        cenario.Servicos.ComCanonicalizer(new SnapshotPublicacaoCanonicalizer());
        cenario.Servicos.CatalogoDeDados.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
            [.. CadastrosVivos.DadosDeModalidade(), VinculoComAUnifesspaDeTeste.Dado]));
        return cenario;
    }

    private static JsonObject ComExigenciaPeloVinculo(CenarioDasExigenciasNaRetificacao cenario, bool naHabilitacao)
    {
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        JsonArray regras = enviado["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray();
        JsonObject regra = (JsonObject)regras[0]!.DeepClone();
        regra["exigenciaChave"] = Chave;
        regras.Add(regra);
        Exigencias(enviado).Add(ExigenciaPeloVinculo((JsonObject)Exigencias(enviado)[0]!.DeepClone(), naHabilitacao));
        return enviado;
    }

    private static JsonObject ExigenciaPeloVinculo(JsonObject exigencia, bool naHabilitacao)
    {
        exigencia["chave"] = Chave;
        exigencia["aplicabilidade"] = "CONDICIONAL";
        exigencia["condicoes"] = JsonNode.Parse("""[[{"codigoDoDado":"VINCULO_ATIVO_GRADUACAO_UNIFESSPA","operador":"IGUAL","valor":true}]]""");
        if (naHabilitacao)
        {
            exigencia["faseChave"] = "habilitacao";
            exigencia["formularioCodigo"] = VinculoComAUnifesspaDeTeste.Formulario;
        }

        return exigencia;
    }

    private static void ConferirVersaoPublicada(VersaoConfiguracao versao)
    {
        JsonNode documentos = JsonNode.Parse(versao.ConfiguracaoCongelada)!["documentosExigidos"]!;
        documentos["exigencias"]!.AsArray().Should().HaveCount(2);
        JsonNode dado = documentos["definicoesDosDados"]!.AsArray()
            .Single(static d => d!["codigoDoDado"]!.GetValue<string>() == VinculoComAUnifesspaDeTeste.Codigo)!;
        dado["origem"]!.GetValue<string>().Should().Be("INTEGRACAO");
        dado["faseDeDisponibilidade"]!.GetValue<string>().Should().Be("HABILITACAO");
    }

    private static JsonArray Exigencias(JsonObject documento) => documento["documentosExigidos"]!["exigencias"]!.AsArray();

    private static string Erros(Result resultado) => string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}: {e.Error.Message}"));
}
