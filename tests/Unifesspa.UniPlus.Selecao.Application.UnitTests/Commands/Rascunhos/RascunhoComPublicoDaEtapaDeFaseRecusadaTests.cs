namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoDeFaseRecusadaDeTeste;

/// <summary>
/// No processo novo, a condição do público de uma etapa tem, ao lado do dado conferido, outro com valor de tipo errado: a cópia dos
/// cadastros é recusada, e a disponibilidade dos dados das bancas é conferida mesmo assim, com a origem do documento.
/// </summary>
public sealed class RascunhoComPublicoDaEtapaDeFaseRecusadaTests
{
    private const string Dado = FotoERgReunidosDeTeste.Membro;
    private const string DadoDeValorErrado = "DADO_DE_VALOR_ERRADO";
    private const string CampoDoValorErrado = "/etapas/0/condicaoDoPublico/0/1/valor";

    [Fact(DisplayName = "O dado do público da etapa pedido só no formulário da fase recusada não é acusado de faltar quando a cópia dos cadastros é recusada")]
    public async Task DadoPedidoSoNoFormularioDaFaseRecusada_NaoEAcusadoDeFaltar() =>
        (await RecusasAsync(Dado)).Should().Equal((CampoDoValorErrado, PredicadoDnfErrorCodes.ValorIncompativelComTipo));

    [Fact(DisplayName = "O dado do público da etapa que nenhum formulário pede continua recusado junto com o valor errado")]
    public async Task DadoQueNenhumFormularioPede_ContinuaRecusado() =>
        (await RecusasAsync(DadoQueNinguemPede)).Should().Equal(
            (CampoDoValorErrado, PredicadoDnfErrorCodes.ValorIncompativelComTipo),
            ("/etapas/0/condicaoDoPublico/0/0/codigoDoDado", DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso));

    private static async Task<IEnumerable<(string?, string)>> RecusasAsync(string citado)
    {
        JsonObject documento = Enviado(Cenario(UsoDoDado.PublicoDaEtapaCita, Dado), UsoDoDado.PublicoDaEtapaCita, citado, faseRecusada: true);
        PedirECitarComValorErrado(documento);
        DadoCandidatoView pedido = DadoDoCandidato();
        PublicacaoDoRascunhoDeTeste rascunho = new(pedido, DadoForaDosFormularios(pedido),
            pedido with { Id = Guid.CreateVersion7(), Codigo = DadoDeValorErrado, Binding = $"CAMPO_FORMULARIO:{DadoDeValorErrado}" });

        (Result resposta, _) = await rascunho.PublicarAsync(rascunho.Existe(documento));

        return resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code));
    }

    private static void PedirECitarComValorErrado(JsonObject documento)
    {
        JsonArray formularios = documento["formularios"]!.AsArray();
        JsonObject naInscricao = formularios[^1]!.DeepClone().AsObject();
        naInscricao["codigo"] = "ZZZ_OUTRO";
        naInscricao["faseChave"] = documento["cronograma"]!["fases"]![0]!["chave"]!.DeepClone();
        naInscricao["itens"]![0]!["codigoDoDado"] = DadoDeValorErrado;
        formularios.Add(naInscricao);
        documento["etapas"]![0]!["condicaoDoPublico"]![0]!.AsArray().Add(Comparacao(DadoDeValorErrado, "texto"));
    }
}
