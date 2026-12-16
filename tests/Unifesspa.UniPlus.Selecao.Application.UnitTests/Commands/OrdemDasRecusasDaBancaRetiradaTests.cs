namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;
using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeProduto;

public sealed class OrdemDasRecusasDaBancaRetiradaTests
{
    [Fact]
    public async Task Retificar_BancaRetiradaCitadaEmDoisCampos_RetornaSequenciaCompleta()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        string chave = cenario.Processo.Etapas.Single().Bancas.Single().Chave.Valor;
        ProdutoDaEtapa produto = cenario.Processo.Etapas.Single().Produtos.Single();
        ((IProdutoPublicado)produto).AtualizarBanca(chave);
        produto.DefinirBancasQuePublicam([ChaveLocal.Criar(chave).Value]);
        JsonObject anterior = DocumentoComReferencias(cenario, chave);
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["etapas"]![0]!["bancas"]!.AsArray().Clear();
        enviado["etapas"]![0]!["nome"] = "Outra etapa";
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/etapas/0/publicacoesPrevistas/0/bancaResponsavelChave", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("/etapas/0/publicacoesPrevistas/0/bancasQuePublicamChaves/0", "DocumentoDaConfiguracao.ChaveInexistente"),
            ("/etapas/0/nome", "Retificacao.AlteracaoAindaNaoAceita"));
    }

    private static JsonObject DocumentoComReferencias(CenarioDeRetificacaoPublicada cenario, string chave)
    {
        JsonObject documento = Documento(cenario);
        documento["etapas"]![0]!["nome"] = "Etapa";
        JsonNode item = documento["etapas"]![0]!["publicacoesPrevistas"]![0]!;
        item["bancaResponsavelChave"] = chave;
        item["bancasQuePublicamChaves"] = new JsonArray(chave);
        return documento;
    }
}
