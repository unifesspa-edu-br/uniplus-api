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
    internal static (List<FieldError> Pessoas, List<FieldError> Autoridade) Conferir(
        IReadOnlyList<string> codigos, Guid? unidadeDaFase,
        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> cadastro,
        EstruturaDasUnidadesAtivas estrutura, string caminhoDaLista, string? caminhoDaFase)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        ArgumentNullException.ThrowIfNull(cadastro);
        ArgumentNullException.ThrowIfNull(estrutura);
        (int Indice, PessoaDoCadastroDeAssinantes? Pessoa, DomainError? Recusa)[] posicoes =
            [.. Enumerable.Range(0, codigos.Count).Select(indice => ConferirPessoa(indice, codigos, cadastro))];
        List<FieldError> pessoas = [.. posicoes.Where(p => p.Recusa is not null)
            .Select(p => new FieldError($"{caminhoDaLista}[{p.Indice}]", p.Recusa!))];
        DomainError? ciclo = unidadeDaFase is { } unidade ? AutoridadeParaAssinar.ErroDoCiclo(unidade, estrutura) : null;
        List<FieldError> autoridade = ciclo is not null ? [new FieldError(caminhoDaFase, ciclo)] :
            unidadeDaFase is { } unidadeAtiva ? [.. posicoes.Where(p => p.Recusa is null)
                .Select(p => CausaDaAutoridade(p.Indice, p.Pessoa!, unidadeAtiva, estrutura, caminhoDaLista)).OfType<FieldError>()] : [];
        return (pessoas, autoridade);
    }

    private static (int Indice, PessoaDoCadastroDeAssinantes? Pessoa, DomainError? Recusa) ConferirPessoa(
        int indice, IReadOnlyList<string> codigos, IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> cadastro)
    {
        cadastro.TryGetValue(codigos[indice], out PessoaDoCadastroDeAssinantes? pessoa);
        bool repetido = codigos.Take(indice).Contains(codigos[indice], StringComparer.Ordinal);
        return (indice, pessoa, RecusaDaPessoa(indice, repetido, pessoa));
    }

    private static FieldError? CausaDaAutoridade(
        int indice, PessoaDoCadastroDeAssinantes pessoa, Guid unidade, EstruturaDasUnidadesAtivas estrutura, string caminhoDaLista) =>
        AutoridadeParaAssinar.Avaliar(pessoa.UnidadeId, unidade, estrutura) == ResultadoDaAutoridade.SemAutoridade
            ? new FieldError($"{caminhoDaLista}[{indice}]", new DomainError(
                AssinantesErrorCodes.SemAutoridadePelaUnidadeDaFase,
                $"A pessoa da posição {indice + 1} não tem autoridade para assinar pela unidade responsável pela fase."))
            : null;

    private static DomainError? RecusaDaPessoa(int indice, bool repetido, PessoaDoCadastroDeAssinantes? pessoa)
    {
        int posicao = indice + 1;

        return (repetido, pessoa) switch
        {
            (true, _) => new DomainError(
                AssinantesErrorCodes.Repetido, $"A posição {posicao} repete uma pessoa já listada nesta fase."),
            (_, null) => new DomainError(
                AssinantesErrorCodes.NaoCadastrado, $"A pessoa da posição {posicao} ainda não confirmou que aceita ser assinante ou não está no cadastro de assinantes."),
            (_, { Ativa: false }) => new DomainError(
                AssinantesErrorCodes.Inativo, $"A pessoa da posição {posicao} está inativa no cadastro de assinantes."),
            (_, { AceiteVigente: false }) => new DomainError(
                AssinantesErrorCodes.SemAceiteVigente, $"A pessoa da posição {posicao} não tem o aceite do papel de assinante em vigor."),
            _ => null,
        };
    }

}
