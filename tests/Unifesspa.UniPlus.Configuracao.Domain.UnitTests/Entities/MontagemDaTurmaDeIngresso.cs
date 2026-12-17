namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

internal static class MontagemDaTurmaDeIngresso
{
    internal const string Curriculo = "2876732";

    /// <summary>A oferta com as vagas anuais dadas (nulo, sem limite declarado); sem argumento, 30 como a Medicina.</summary>
    internal static OfertaCurso OfertaCom(int? vagasAnuais = 30) =>
        MontagemDaOfertaDeCurso.Criar(d => d with { VagasAnuaisAutorizadas = vagasAnuais }).Value!;

    /// <summary>A declaração da turma 1 de 2027, período 2, com 15 vagas; o teste informa só o que difere dela.</summary>
    internal static DeclaracaoDaTurmaDeIngresso Declaracao(Func<DeclaracaoDaTurmaDeIngresso, DeclaracaoDaTurmaDeIngresso>? ajuste = null)
    {
        DeclaracaoDaTurmaDeIngresso padrao = new(1, "Entrada do 1º semestre", 2027, 2, 15, Curriculo);

        return ajuste?.Invoke(padrao) ?? padrao;
    }

    internal static TurmaDeIngresso Cadastrar(OfertaCurso oferta, Func<DeclaracaoDaTurmaDeIngresso, DeclaracaoDaTurmaDeIngresso>? ajuste = null) =>
        oferta.CadastrarTurmaDeIngresso(Declaracao(ajuste)).Value!;

    /// <summary>Os campos e códigos de cada recusa, na ordem em que a resposta as traz.</summary>
    internal static (string? Campo, string Codigo)[] Recusas(Result resultado) =>
        [.. resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code))];

    internal static (string? Campo, string Codigo)[] Recusas<T>(Result<T> resultado) =>
        [.. resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code))];
}
