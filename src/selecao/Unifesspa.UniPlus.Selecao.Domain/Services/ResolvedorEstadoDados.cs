namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Resolve o estado de cada dado do candidato a partir do grafo de coleta congelado e das
/// respostas que ele efetivamente deu. É a ponte entre a configuração — quais campos
/// existem e sob que pré-condição — e a álgebra que avalia gatilhos.
/// </summary>
/// <remarks>
/// <para>
/// Função pura: a mesma entrada produz sempre a mesma saída, sem tocar em banco nem em relógio.
/// Isso é o que torna a <b>invalidação de resposta obsoleta</b> uma propriedade da resolução em
/// vez de uma operação de escrita — quando a pré-condição de um campo passa a ser falsa, o dado
/// resolve não-aplicável e a resposta que estava lá simplesmente não entra no resultado, sem
/// precisar apagá-la de lugar nenhum.
/// </para>
/// <para>
/// A avaliação é a do avaliador de formulário compartilhado (ADR-0135): cada seção é uma página,
/// com a exibição da seção, na ordem dos formulários e das seções, e os dados na ordem de coleta,
/// com a pré-condição como exibição, a obrigatoriedade e as restrições de valor do campo — a
/// resposta que viola uma restrição não vale. Nenhuma página é dada como concluída, então um campo aplicável sem resposta fica pendente.
/// </para>
/// </remarks>
public static class ResolvedorEstadoDados
{
    /// <summary>
    /// Resolve todos os dados coletados pelo processo.
    /// </summary>
    /// <param name="formularios">Os formulários do processo, com as seções e a exibição de cada uma.</param>
    /// <param name="dadosColetados">O grafo de coleta — dados, ordem e pré-condições.</param>
    /// <param name="derivacoes">
    /// As derivações por regra do processo, avaliadas entre os campos: uma regra de campo pode citar
    /// o derivado cujas dependências são campos anteriores.
    /// </param>
    /// <param name="respostasBrutas">
    /// O que o candidato respondeu, por código de dado. Uma chave que não corresponde a dado
    /// coletado é <b>ignorada</b>: o grafo é a autoridade sobre o que existe, e uma resposta órfã
    /// não deve criar um dado que a configuração não prevê.
    /// </param>
    /// <param name="valoresOfertados">
    /// Os valores que o processo oferta a cada dado categórico coletado, congelados no edital. Uma
    /// resposta com valor fora da oferta <b>não vale</b>: o dado fica sem resposta e nunca satisfaz
    /// uma condição, mesmo que a condição cite aquele valor — por exemplo, uma opção retirada numa
    /// retificação ou um município que deixou a área do FADA.
    /// </param>
    public static IReadOnlyDictionary<string, DadoResolvido> Resolver(
        IReadOnlyCollection<FormularioProcesso> formularios,
        IReadOnlyCollection<DadoColetado> dadosColetados,
        IReadOnlyList<DerivacaoDoDado> derivacoes,
        IReadOnlyDictionary<string, JsonElement> respostasBrutas,
        IReadOnlyDictionary<string, IReadOnlySet<string>> valoresOfertados)
    {
        ArgumentNullException.ThrowIfNull(formularios);
        ArgumentNullException.ThrowIfNull(dadosColetados);
        ArgumentNullException.ThrowIfNull(derivacoes);
        ArgumentNullException.ThrowIfNull(respostasBrutas);
        ArgumentNullException.ThrowIfNull(valoresOfertados);

        AvaliacaoFormulario avaliacao = AvaliadorFormulario.Avaliar(
            DefinicaoDoProcesso.Montar(formularios, dadosColetados, grupos: [], termos: [], derivacoes, agregados: []),
            EntradaAvaliacaoFormulario.SoComRespostas(RespostaDeCampo.DentroDaOferta(respostasBrutas, valoresOfertados)));

        // Os derivados entram só na avaliação; o resultado é o estado dos dados coletados.
        return dadosColetados.ToDictionary(static f => f.DadoCodigo, f => avaliacao.Dados[f.DadoCodigo], StringComparer.Ordinal);
    }
}
