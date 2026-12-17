namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// As recusas da lista de assinantes de uma fase, as mesmas ao configurar e ao emitir. Cada posição
/// recebe no máximo uma recusa, a primeira na ordem em que orienta: a pessoa repetida sai primeiro, a
/// desconhecida em seguida; inativa antes de sem aceite, porque quem está inativo não aceita nada;
/// a autoridade vem por último, porque só faz sentido para quem pode assinar. A mensagem cita a
/// posição, nunca o código nem o nome da pessoa.
/// </summary>
internal static class RegrasDosAssinantes
{
    internal static Result Conferir(
        IReadOnlyList<string> codigos,
        Guid? unidadeDaFase,
        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> cadastro,
        EstruturaDasUnidadesAtivas estrutura,
        string caminhoDaLista,
        string? caminhoDaFase)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        ArgumentNullException.ThrowIfNull(cadastro);
        ArgumentNullException.ThrowIfNull(estrutura);

        List<FieldError> recusas = CausasDasPessoas(codigos, cadastro, caminhoDaLista);
        recusas.AddRange(CausasDaAutoridade(codigos, unidadeDaFase, cadastro, estrutura, caminhoDaLista, caminhoDaFase));
        return recusas.Count == 0 ? Result.Success() : Result.ValidationFailure(recusas);
    }

    private static List<FieldError> CausasDasPessoas(
        IReadOnlyList<string> codigos, IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> cadastro, string caminhoDaLista)
    {
        List<FieldError> causas = [];
        for (int indice = 0; indice < codigos.Count; indice++)
        {
            cadastro.TryGetValue(codigos[indice], out PessoaDoCadastroDeAssinantes? pessoa);
            bool repetido = codigos.Take(indice).Contains(codigos[indice], StringComparer.Ordinal);
            if (RecusaDaPessoa(indice, repetido, pessoa) is { } recusa)
            {
                causas.Add(new FieldError($"{caminhoDaLista}[{indice}]", recusa));
            }
        }

        return causas;
    }

    private static List<FieldError> CausasDaAutoridade(
        IReadOnlyList<string> codigos, Guid? unidadeDaFase, IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> cadastro,
        EstruturaDasUnidadesAtivas estrutura, string caminhoDaLista, string? caminhoDaFase)
    {
        if (unidadeDaFase is not { } unidade) return [];
        if (CausaDoCiclo(unidade, estrutura, caminhoDaFase) is { } ciclo) return [ciclo];
        return [.. Enumerable.Range(0, codigos.Count)
            .Select(indice => CausaDaAutoridadeNaPosicao(indice, codigos, unidade, cadastro, estrutura, caminhoDaLista))
            .OfType<FieldError>()];
    }

    private static FieldError? CausaDaAutoridadeNaPosicao(
        int indice, IReadOnlyList<string> codigos, Guid unidade, IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> cadastro,
        EstruturaDasUnidadesAtivas estrutura, string caminhoDaLista)
    {
        cadastro.TryGetValue(codigos[indice], out PessoaDoCadastroDeAssinantes? pessoa);
        bool repetido = codigos.Take(indice).Contains(codigos[indice], StringComparer.Ordinal);
        if (RecusaDaPessoa(indice, repetido, pessoa) is not null ||
            AutoridadeParaAssinar.Avaliar(pessoa!.UnidadeId, unidade, estrutura) != ResultadoDaAutoridade.SemAutoridade)
        {
            return null;
        }

        return new FieldError($"{caminhoDaLista}[{indice}]", new DomainError(
            AssinantesErrorCodes.SemAutoridadePelaUnidadeDaFase,
            $"A pessoa da posição {indice + 1} não tem autoridade para assinar pela unidade responsável pela fase."));
    }

    private static FieldError? CausaDoCiclo(Guid unidade, EstruturaDasUnidadesAtivas estrutura, string? caminhoDaFase) =>
        AutoridadeParaAssinar.Avaliar(unidade, unidade, estrutura) == ResultadoDaAutoridade.HierarquiaComCiclo
            ? new FieldError(caminhoDaFase, new DomainError(AssinantesErrorCodes.HierarquiaComCiclo,
                "A hierarquia das unidades forma um ciclo; a autoridade para assinar não pode ser conferida."))
            : null;

    private static DomainError? RecusaDaPessoa(int indice, bool repetido, PessoaDoCadastroDeAssinantes? pessoa)
    {
        int posicao = indice + 1;

        return (repetido, pessoa) switch
        {
            (true, _) => new DomainError(
                AssinantesErrorCodes.Repetido, $"A posição {posicao} repete uma pessoa já listada nesta fase."),
            (_, null) => new DomainError(
                AssinantesErrorCodes.NaoCadastrado, $"A pessoa da posição {posicao} não consta do cadastro de assinantes."),
            (_, { Ativa: false }) => new DomainError(
                AssinantesErrorCodes.Inativo, $"A pessoa da posição {posicao} está inativa no cadastro de assinantes."),
            (_, { AceiteVigente: false }) => new DomainError(
                AssinantesErrorCodes.SemAceiteVigente, $"A pessoa da posição {posicao} não tem o aceite do papel de assinante em vigor."),
            _ => null,
        };
    }

}
