namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

/// <summary>A forma de abertura que o recurso declara: opcional, e o código desconhecido é recusado citando o valor escrito.</summary>
internal static class FormaDeAberturaDoRecursoDeclarada
{
    internal const string Campo = "formaDeAberturaDoRecurso";

    /// <summary>A forma conhecida, ou nulo quando o código está ausente ou não é aceito.</summary>
    internal static FormaDeAberturaDoRecurso? Conferida(string? codigo) =>
        codigo is not null && CatalogoDe<FormaDeAberturaDoRecurso>.TentarObter(codigo, out FormaDeAberturaDoRecurso forma) ? forma : null;

    internal static RecusaDosParametrosDoRecurso? Recusa(string? codigo) =>
        codigo is null || Conferida(codigo) is not null
            ? null
            : new(
                MotivoDaRecusaDosParametros.FormaDeAberturaDesconhecida,
                Campo,
                $"A forma de abertura do recurso \"{RegraDeDivisaoDeVotosDaEtapa.Resumida(codigo)}\" não é aceita. "
                + $"Escolha uma das formas {string.Join(" ou ", CatalogoDe<FormaDeAberturaDoRecurso>.Todos().Select(static forma => $"\"{forma.Rotulo}\""))}, ou retire a declaração.");
}
