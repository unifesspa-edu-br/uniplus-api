namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Calcula a nota da pessoa candidata em cada oferta de curso que ela escolheu.</summary>
internal static class ParticipacoesDaPessoa
{
    /// <returns>Uma participação por opção de curso, na ordem das opções.</returns>
    /// <exception cref="InvalidOperationException">
    /// A inscrição não tem a 1ª opção de curso, ou as edições do ENEM lidas para uma oferta não são as que a pessoa indicou.
    /// </exception>
    internal static IReadOnlyList<ParticipacaoNaOferta> Calcular(RegrasDaClassificacaoDoProcesso regras, PessoaNoCalculo pessoa)
    {
        ConfiguracaoDoFada? acrescimo = DireitoAoAcrescimo.De(regras.Vagas.Fada, pessoa.Dados);
        return [.. Opcoes(pessoa.Dados).Select((oferta, indice) => Participacao(regras, pessoa, oferta, indice + 1, acrescimo))];
    }

    private static Guid[] Opcoes(DadosDaInscricaoNoCalculo inscricao) => inscricao.Opcoes switch
    {
        { Primeira: { } primeira, Segunda: { } segunda } => [primeira, segunda],
        { Primeira: { } primeira } => [primeira],
        _ => throw new InvalidOperationException($"{inscricao}: a inscrição não tem a 1ª opção de curso."),
    };

    private static ParticipacaoNaOferta Participacao(
        RegrasDaClassificacaoDoProcesso regras, PessoaNoCalculo pessoa, Guid oferta, int numeroDaOpcao, ConfiguracaoDoFada? acrescimo)
    {
        IReadOnlyList<EdicaoDoEnemNaOferta> edicoes = EdicoesNa(oferta, pessoa);
        if (edicoes.Count == 0)
            return new(pessoa.Dados, oferta, numeroDaOpcao, Edicoes: null, Nota: null);
        ResultadoDaEscolhaDaEdicao escolha = EscolhaDaEdicaoDoEnem.Escolher(regras.Escolha, edicoes, acrescimo);
        NotaFinalDaOferta? nota = escolha.Usada?.Comparada.Edicao.Media is { } media
            ? CalculoDaNotaFinal.Calcular(media, regras.Escolha.Precisao, acrescimo)
            : null;
        return new(pessoa.Dados, oferta, numeroDaOpcao, escolha, nota);
    }

    // Uma edição indicada e não lida deixaria de ser comparada sem ninguém saber.
    private static IReadOnlyList<EdicaoDoEnemNaOferta> EdicoesNa(Guid oferta, PessoaNoCalculo pessoa)
    {
        IReadOnlyList<EdicaoDoEnemNaOferta> lidas = pessoa.EdicoesPorOferta.GetValueOrDefault(oferta, []);
        return lidas.Select(static lida => lida.Edicao).ToHashSet().SetEquals(pessoa.Dados.Edicoes)
            ? lidas
            : throw new InvalidOperationException($"{pessoa.Dados}: as edições do ENEM lidas para a oferta {oferta} não são as indicadas na inscrição.");
    }
}
