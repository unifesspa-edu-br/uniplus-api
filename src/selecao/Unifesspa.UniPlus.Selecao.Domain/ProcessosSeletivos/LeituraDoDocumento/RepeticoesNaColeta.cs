namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// Os códigos que o documento repete na coleta: o formulário, o dado do item, o grupo e o campo do grupo, o termo e o dado calculado.
/// Vale a primeira ocorrência, na ordem do documento, e a recusa vai para cada ocorrência seguinte, no campo do código, com o código
/// de erro que a regra de domínio já tem. O dado que um formulário usa e outro também é recusado no segundo, como na tela. A
/// ocorrência se acha pelo caminho da parte no documento (<c>formularios[1].itens[3]</c>); a recusa nunca repete o código escrito.
/// </summary>
internal sealed record RepeticoesNaColeta(IReadOnlyDictionary<string, FieldError> RecusasPorParte, IReadOnlyDictionary<string, int> PrimeiroFormulario)
{
    private const int FormularioExistente = -1;

    /// <summary>A recusa da repetição da parte no caminho dado, no campo relativo a ela; nula quando a parte não repete código.</summary>
    internal FieldError? Da(string caminhoDaParte) => RecusasPorParte.GetValueOrDefault(caminhoDaParte);

    internal static RepeticoesNaColeta De(IReadOnlyList<FormularioNoDocumento> formularios, IReadOnlyList<CalculoNoDocumento> calculos, IReadOnlySet<string>? dadosDeOutrosFormularios = null)
    {
        Dictionary<string, FieldError> recusas = new(StringComparer.Ordinal);
        DosFormularios(formularios, recusas);
        DosCalculos(calculos, recusas);

        return new(recusas, (dadosDeOutrosFormularios ?? new HashSet<string>(StringComparer.Ordinal))
            .ToDictionary(static codigo => codigo, static _ => FormularioExistente, StringComparer.Ordinal));
    }

    private static void DosFormularios(IReadOnlyList<FormularioNoDocumento> formularios, Dictionary<string, FieldError> recusas)
    {
        HashSet<string> vistos = new(StringComparer.Ordinal);
        foreach (FormularioNoDocumento formulario in formularios)
        {
            if (formulario.Codigo is not null && !vistos.Add(formulario.Codigo))
            {
                Registrar(recusas, $"formularios[{formulario.PosicaoNoDocumento}]", "codigo", FormulariosDeclaradosErrorCodes.CodigoDuplicado, "O código do formulário já identifica outro formulário do processo.");
            }

            DosTermos(formulario, recusas);
        }
    }

    private static void DosTermos(FormularioNoDocumento formulario, Dictionary<string, FieldError> recusas)
    {
        IReadOnlyList<(string?, int?)?> termos = [.. formulario.Termos.Select(static termo => ((string?, int?)?)(termo.Codigo, termo.PosicaoNoDocumento + 1))];
        foreach (FieldError recusa in FormaDoTermo.ConferirUnicidade(termos).Where(static recusa => recusa.Field!.EndsWith(".codigo", StringComparison.Ordinal)))
        {
            int posicao = formulario.Termos[PosicaoNaLista(recusa.Field!)].PosicaoNoDocumento;
            Registrar(recusas, PartesRecusadasDaColeta.DoTermo($"formularios[{formulario.PosicaoNoDocumento}]", posicao), "codigo", recusa.Error.Code, "O código aparece em mais de um termo do formulário.");
        }
    }

    /// <summary>
    /// As repetições com os códigos dos itens e dos grupos de um formulário que a leitura adotou, na ordem do documento: recusa a repetição
    /// no formulário ou em outro já registrado. O formulário recusado não se registra: o código dele não repete nem faz repetir outro.
    /// </summary>
    internal RepeticoesNaColeta ComOsDadosDoFormularioAdotado(FormularioNoDocumento formulario)
    {
        ArgumentNullException.ThrowIfNull(formulario);

        Dictionary<string, FieldError> recusas = new(RecusasPorParte, StringComparer.Ordinal);
        Dictionary<string, int> primeiro = new(PrimeiroFormulario, StringComparer.Ordinal);
        foreach ((string? codigo, string caminho, string campo) in CodigosDosDados(formulario))
        {
            Conferir(formulario.PosicaoNoDocumento, codigo, (caminho, campo), primeiro, recusas);
        }

        return new(recusas, primeiro);
    }

    private static IEnumerable<(string? Codigo, string Caminho, string Campo)> CodigosDosDados(FormularioNoDocumento formulario)
    {
        string caminho = $"formularios[{formulario.PosicaoNoDocumento}]";
        foreach (ItemNoDocumento item in formulario.Itens)
        {
            yield return (item.CodigoDoDado, PartesRecusadasDaColeta.DoItem(caminho, item.PosicaoNoDocumento), "codigoDoDado");
        }

        foreach ((string?, string, string) codigo in formulario.Grupos.SelectMany(grupo => CodigosDoGrupo(grupo, PartesRecusadasDaColeta.DoGrupo(caminho, grupo.PosicaoNoDocumento))))
        {
            yield return codigo;
        }
    }

    private static IEnumerable<(string? Codigo, string Caminho, string Campo)> CodigosDoGrupo(GrupoNoDocumento grupo, string caminho) =>
    [
        (grupo.Codigo, caminho, "codigo"),
        .. grupo.Subitens.Select(campo => (campo.CodigoDoDado, $"{caminho}.subitens[{campo.PosicaoNoDocumento}]", "codigoDoDado")),
    ];

    private static void Conferir(int formulario, string? codigo, (string Caminho, string Campo) parte, Dictionary<string, int> primeiro, Dictionary<string, FieldError> recusas)
    {
        if (string.IsNullOrWhiteSpace(codigo) || primeiro.TryAdd(codigo, formulario))
        {
            return;
        }

        bool noMesmoFormulario = primeiro[codigo] == formulario;
        Registrar(
            recusas,
            parte.Caminho,
            parte.Campo,
            noMesmoFormulario ? GrafoFormularioErrorCodes.DadoDuplicado : DadoColetadoErrorCodes.DadoDuplicado,
            noMesmoFormulario ? "O código aparece mais de uma vez no formulário, entre dados e grupos." : "O código já é usado por um dado ou grupo de outro formulário do processo.");
    }

    private static void DosCalculos(IReadOnlyList<CalculoNoDocumento> calculos, Dictionary<string, FieldError> recusas)
    {
        HashSet<string> vistos = new(StringComparer.Ordinal);
        foreach (CalculoNoDocumento calculo in calculos)
        {
            if (calculo.CodigoDoDado is not null && !vistos.Add(calculo.CodigoDoDado))
            {
                Registrar(
                    recusas,
                    PartesRecusadasDaColeta.DoCalculo(calculo.PosicaoNoDocumento),
                    "codigoDoDado",
                    ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado,
                    "Há dado do candidato com mais de uma configuração de derivação neste processo.");
            }
        }
    }

    private static void Registrar(Dictionary<string, FieldError> recusas, string caminhoDaParte, string campo, string codigo, string mensagem) =>
        recusas[caminhoDaParte] = new FieldError(campo, new DomainError(codigo, mensagem));

    private static int PosicaoNaLista(string campo) =>
        int.Parse(campo.AsSpan(campo.IndexOf('[', StringComparison.Ordinal) + 1, campo.IndexOf(']', StringComparison.Ordinal) - campo.IndexOf('[', StringComparison.Ordinal) - 1), System.Globalization.CultureInfo.InvariantCulture);
}
