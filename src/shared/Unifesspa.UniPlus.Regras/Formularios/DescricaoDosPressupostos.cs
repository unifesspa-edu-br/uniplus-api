namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;

/// <summary>
/// O que descreve os dados que as regras de um formulário citam e ele não pergunta: os campos dos
/// outros formulários, que dão a apresentação do que eles perguntam; a apresentação do catálogo, para o
/// que nenhum formulário pergunta; e os agregados sobre os grupos, que com os derivados do sistema dizem
/// de que dados cada dado calculado é calculado.
/// </summary>
public sealed record DescricaoDosPressupostos(
    IReadOnlyList<CampoApresentado> CamposDosOutrosFormularios,
    IReadOnlyDictionary<string, ApresentacaoDoDado> ApresentacaoDosNaoPerguntados,
    IReadOnlyList<DefinicaoAgregado> Agregados)
{
    /// <summary>Um pressuposto por código, na ordem dada.</summary>
    public IReadOnlyList<DadoPressuposto> Descrever(IReadOnlyList<string> codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);

        Dictionary<string, CampoApresentado> perguntados = PerguntadosPorOutros();
        Dictionary<string, IReadOnlyList<string>> calculadosDe = CalculadosDe();

        return [.. codigos.Select(codigo => perguntados.TryGetValue(codigo, out CampoApresentado? campo)
            ? PerguntadoPor(campo)
            : DoCatalogo(codigo, calculadosDe))];
    }

    /// <summary>O primeiro campo que pergunta o dado é o que vale.</summary>
    private Dictionary<string, CampoApresentado> PerguntadosPorOutros()
    {
        Dictionary<string, CampoApresentado> perguntados = new(StringComparer.Ordinal);
        foreach (CampoApresentado campo in CamposDosOutrosFormularios)
        {
            perguntados.TryAdd(campo.DadoCodigo, campo);
        }

        return perguntados;
    }

    private Dictionary<string, IReadOnlyList<string>> CalculadosDe()
    {
        Dictionary<string, IReadOnlyList<string>> calculadosDe = new(DerivadosDoSistema.Dependencias, StringComparer.Ordinal);
        foreach (DefinicaoAgregado agregado in Agregados)
        {
            calculadosDe[agregado.Codigo] = [agregado.DadoDeMembro];
        }

        return calculadosDe;
    }

    private static DadoPressuposto PerguntadoPor(CampoApresentado campo) =>
        new(
            campo.DadoCodigo,
            campo.Apresentacao.Rotulo,
            campo.Apresentacao.TipoDeCampo,
            campo.Formato,
            campo.ValoresSelecionaveis,
            null);

    private DadoPressuposto DoCatalogo(string codigo, Dictionary<string, IReadOnlyList<string>> calculadosDe)
    {
        ApresentacaoDoDado? apresentacao = ApresentacaoDosNaoPerguntados.GetValueOrDefault(codigo);
        CodigoComRotulo<TipoDeCampo>? tipoDeCampo = apresentacao?.TipoDeCampo is { } tipo ? CodigoComRotulo<TipoDeCampo>.De(tipo) : null;
        return new(codigo, apresentacao?.Rotulo, tipoDeCampo, null, null, calculadosDe.GetValueOrDefault(codigo));
    }
}
