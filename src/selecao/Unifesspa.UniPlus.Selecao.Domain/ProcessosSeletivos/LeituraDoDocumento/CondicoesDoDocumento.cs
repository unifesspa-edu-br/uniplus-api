namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As condições sobre dado do candidato que o documento escreve, lidas pela mesma forma da tela: as alternativas viram o predicado, e a
/// obrigatoriedade, o tipo mais o predicado. Cada recusa vem no caminho da condição, na forma do documento (<c>exibicao[0][1].codigoDoDado</c>).
/// O dado que a condição cita ter ou não ter o catálogo é conferido à parte, pela leitura de quem cita.
/// </summary>
internal static class CondicoesDoDocumento
{
    private static readonly JsonElement SemValor = JsonSerializer.SerializeToElement<string?>(null);

    internal static readonly DomainError AlternativasVazias = new(
        "ClausulaDnf.ClausulaVazia", "A condição precisa de ao menos uma alternativa; omita-a para valer sempre.");

    /// <summary>As alternativas na forma que as regras do formulário leem; a lista vazia é a ausência de condição.</summary>
    internal static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Entrada(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? alternativas) =>
        [.. (alternativas ?? []).Select(static alternativa => (IReadOnlyList<CondicaoPrecondicaoInput>)[.. alternativa.Select(Condicao)])];

    private static CondicaoPrecondicaoInput Condicao(CondicaoSobreDadoNoDocumento condicao) =>
        new(condicao.CodigoDoDado ?? string.Empty, condicao.Operador, condicao.Valor ?? SemValor);

    /// <summary>
    /// O predicado das alternativas e as recusas dele no campo dado. A condição ausente (nula) vale sempre e fica sem predicado. A lista
    /// vazia seria a condição que nunca é verdadeira, e a declaração guarda as condições por linha: sem linha, o item valeria sempre.
    /// Por isso é recusada no campo, e o predicado recusado fica nulo.
    /// </summary>
    internal static ParteLida<PredicadoDnf> Predicado(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? alternativas, string campo) => alternativas switch
    {
        null => ParteLida<PredicadoDnf>.Ausente,
        { Count: 0 } => ParteLida<PredicadoDnf>.Recusada([new FieldError(campo, AlternativasVazias)]),
        _ => PredicadoDasAlternativas(alternativas, campo),
    };

    private static ParteLida<PredicadoDnf> PredicadoDasAlternativas(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>> alternativas, string campo)
    {
        PredicadoLido lido = EntradaDeRegras.LerPredicado(Entrada(alternativas));

        return lido.Recusas.Count > 0
            ? ParteLida<PredicadoDnf>.Recusada(NomesNoDocumento.DoDocumento(lido.Recusas.Select(recusa => recusa.NoCaminhoDoItem(campo)))) with { Parcial = lido.ParaAConferencia }
            : lido.Completo is { } predicado ? ParteLida<PredicadoDnf>.Montada(predicado) : ParteLida<PredicadoDnf>.Ausente;
    }

    /// <summary>
    /// A obrigatoriedade e as recusas dela; é nula quando recusada, com o predicado recusado ou o tipo inválido. O código da recusa do
    /// tipo é o da parte que a declara: o item e o termo têm o seu.
    /// </summary>
    internal static (Obrigatoriedade? Obrigatoriedade, IReadOnlyList<FieldError> Recusas, PredicadoDnf? Predicado) Obrigatoriedade(
        ObrigatoriedadeNoDocumento? lida, string campo, string codigoDaRecusaDoTipo)
    {
        ParteLida<PredicadoDnf> predicado = Predicado(lida?.Quando, $"{campo}.quando");
        List<FieldError> recusas = [.. predicado.Recusas];
        // A lista vazia já é recusada por si e não deve tornar incoerente um tipo reconhecido.
        bool valida = EntradaDeRegras.ObrigatoriedadeTemFormaValida(lida?.Tipo, lida?.Quando is not null)
            || (lida?.Quando is { Count: 0 } && EntradaDeRegras.ObrigatoriedadeTemFormaValida(lida.Tipo, false));
        if (!valida)
        {
            recusas.Add(new FieldError(campo, RecusaDoTipo(codigoDaRecusaDoTipo)));
        }

        Obrigatoriedade? obrigatoriedade = recusas.Count == 0 ? EntradaDeRegras.Obrigatoriedade(lida?.Tipo, predicado.Valor) : null;
        return (obrigatoriedade, recusas, predicado.ParaConferencia);
    }

    private static DomainError RecusaDoTipo(string codigo) =>
        new(codigo, "A obrigatoriedade é SEMPRE ou NUNCA, sem predicado, ou QUANDO, com predicado.");

    /// <summary>O código do dado de cada condição das alternativas, com o caminho dela, para a leitura de quem cita conferir o catálogo.</summary>
    internal static IEnumerable<(string Caminho, string Codigo)> DadosCitados(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? alternativas, string campo) =>
        (alternativas ?? []).SelectMany((alternativa, clausula) => alternativa
            .Select((condicao, posicao) => (Caminho: $"{campo}[{clausula}][{posicao}].codigoDoDado", Codigo: condicao.CodigoDoDado))
            .Where(static citado => citado.Codigo is not null)
            .Select(static citado => (citado.Caminho, citado.Codigo!)));

    /// <summary>A recusa do dado que o catálogo não tem, no campo da condição que o cita; não repete o código escrito.</summary>
    internal static IEnumerable<FieldError> DadosInexistentes(
        IEnumerable<(string Caminho, string Codigo)> citados, CadastrosCitadosNoDocumento cadastros) =>
        citados
            .Where(citado => cadastros.DadoDoCandidato(citado.Codigo) is null)
            .Select(static citado => new FieldError(citado.Caminho, new DomainError(
                PredicadoDnfErrorCodes.DadoDesconhecido, "O dado do candidato citado pela condição não existe no catálogo.")));
}
