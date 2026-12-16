namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As modalidades da convocação que a banca atende e os itens de conferência dela, como o envelope os guarda.</summary>
internal readonly record struct ConferenciaDaBancaLida(FiltroDeModalidadesLido Modalidades, IReadOnlyList<ItemDeConferencia> Itens)
{
    internal static ConferenciaDaBancaLida Ausente => new(FiltroDeModalidadesLido.Ausente, []);
}

/// <summary>
/// O que a banca da fase e a da etapa guardam sobre as modalidades que atendem e os itens que conferem. Obrigatórios no envelope a partir da 0.0.60,
/// com a marca falsa e as listas vazias quando a banca não declara; recusados no 0.0.59, que a leitura assume sem declaração.
/// </summary>
internal static class ConferenciaDaBancaNoEnvelope
{
    internal static readonly string[] Chaves = [.. FiltroDeModalidadesNoEnvelope.Chaves, ItensDeConferenciaNoEnvelope.Chave];

    internal static void Escrever(JsonObject banca, bool declarado, IEnumerable<ModalidadeDaConvocacaoCopiada> modalidades, IEnumerable<ItemDeConferencia> itens)
    {
        FiltroDeModalidadesNoEnvelope.Escrever(banca, declarado, modalidades);
        ItensDeConferenciaNoEnvelope.Escrever(banca, itens);
    }

    internal static ConferenciaDaBancaLida Ler(LeitorEnvelope leitor, JsonObject banca, string path)
    {
        FiltroDeModalidadesLido modalidades = FiltroDeModalidadesNoEnvelope.Ler(leitor, banca, path);

        return leitor.Falhou ? ConferenciaDaBancaLida.Ausente : new(modalidades, ItensDeConferenciaNoEnvelope.Ler(leitor, banca, path));
    }
}
