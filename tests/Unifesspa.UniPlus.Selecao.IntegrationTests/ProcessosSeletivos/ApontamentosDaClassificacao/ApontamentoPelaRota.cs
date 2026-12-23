namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApontamentosDaClassificacao;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

/// <summary>Os pedidos de apontamento que os integrantes da banca do cenário fazem à rota.</summary>
internal static class ApontamentoPelaRota
{
    internal const string Recurso = "apontamentos-da-classificacao";
    internal const string Texto = "Nota fictícia divergente do boletim";

    internal static Task<HttpResponseMessage> ApontarAsync(this BancaDoParecerPeloEndpoint banca, string conta, object corpo) =>
        banca.RequisitarAsync(HttpMethod.Post, banca.Rota(Recurso), conta, (JsonSerializer.Serialize(corpo), Guid.NewGuid().ToString()));

    internal static object DaPessoa(CalculoDaClassificacao calculo, Guid inscricao, string texto = Texto) => new
    {
        calculoId = calculo.Id,
        textoDoErro = texto,
        inscricaoId = inscricao,
        ofertaCursoOrigemId = calculo.Ofertas.Single().OfertaCursoOrigemId,
    };
}
