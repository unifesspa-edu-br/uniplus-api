namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>Acha, no documento enviado, a posição de cada parte de uma lista da configuração cuja ordem o documento pode trocar.</summary>
internal static class PartesNoDocumentoEnviado
{
    /// <summary>
    /// A posição enviada de cada parte, na ordem da configuração; cada parte enviada corresponde a uma só da configuração. Nulo quando
    /// alguma não está no documento: a lista mudou, e a mudança tem a própria recusa.
    /// </summary>
    internal static IReadOnlyList<int>? Posicoes<TParte, TEnviada>(
        IEnumerable<TParte> daConfiguracao, IEnumerable<TEnviada> enviadas, Func<TEnviada, int> posicaoEnviada, Func<TParte, TEnviada, bool> correspondem)
    {
        List<TEnviada> restantes = [.. enviadas];
        List<int> posicoes = [];
        foreach (TParte parte in daConfiguracao)
        {
            int indice = restantes.FindIndex(enviada => correspondem(parte, enviada));
            if (indice < 0) return null;
            posicoes.Add(posicaoEnviada(restantes[indice]));
            restantes.RemoveAt(indice);
        }

        return posicoes;
    }

    /// <summary>A posição enviada de cada código de uma lista só de códigos.</summary>
    internal static IReadOnlyList<int>? Posicoes(IEnumerable<string> daConfiguracao, IEnumerable<string> enviados) =>
        Posicoes(daConfiguracao, enviados.Select(static (codigo, posicao) => (Codigo: codigo, Posicao: posicao)),
            static enviado => enviado.Posicao, static (codigo, enviado) => codigo == enviado.Codigo);

    /// <summary>Se as duas listas têm as mesmas partes, cada uma tantas vezes quantas na outra, em qualquer ordem.</summary>
    internal static bool MesmasPartes<TParte>(IReadOnlyCollection<TParte> daConfiguracao, IReadOnlyCollection<TParte> enviadas, Func<TParte, TParte, bool> correspondem) =>
        daConfiguracao.Count == enviadas.Count && Posicoes(daConfiguracao, enviadas, static _ => 0, correspondem) is not null;

    /// <summary>As listas em que todas as partes foram achadas.</summary>
    internal static IEnumerable<(string Lista, IReadOnlyList<int> Posicoes)> Achadas(IEnumerable<(string Lista, IReadOnlyList<int>? Posicoes)> listas) =>
        listas.Where(static lista => lista.Posicoes is not null).Select(static lista => (lista.Lista, lista.Posicoes!));
}
