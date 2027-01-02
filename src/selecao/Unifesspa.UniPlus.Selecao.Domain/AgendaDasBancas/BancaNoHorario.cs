namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>A composição da banca e o que foi declarado para ela.</summary>
public sealed record BancaNoHorario(ComposicaoDaBanca Composicao, ComposicaoDeclarada? Declarada)
{
    internal FaltaNaBanca? FaltaEntre(DateTimeOffset inicio, DateTimeOffset fim) =>
        EscolhaDaEntrevista.PrimeiraFaltaDurante(Composicao, Declarada, inicio, fim);
}
