namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O catálogo de dados na forma em que a escrita do formulário do processo confere as regras: a
/// view de cada dado, o registro neutro das regras compartilhadas, o vocabulário dos predicados e o
/// domínio dos categóricos cujos valores vêm do próprio processo.
/// </summary>
internal sealed record ContextoDoCatalogo(
    IReadOnlyDictionary<string, DadoCandidatoView> Dados,
    IReadOnlyDictionary<string, DadoDoCatalogo> DadosDasRegras,
    IReadOnlyDictionary<string, DescritorDadoCandidato> Vocabulario,
    IReadOnlyDictionary<string, DominioDeValores> DominiosDinamicos)
{
    public ListasVaziasJaGravadas ListasVaziasJaGravadas { get; init; } = ListasVaziasJaGravadas.Nenhuma;

    public ContextoDoCatalogo ComListasJaGravadas(ListasVaziasJaGravadas listas) => this with { ListasVaziasJaGravadas = listas };

    public IReadOnlySet<string> DadosDeModalidadeSemConferenciaDeValor { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    public ContextoDoCatalogo ComModalidadesSemConferenciaDeValor()
    {
        HashSet<string> codigos = new(VocabularioDeDados.ComValoresDeModalidade(Dados.Values).Codigos, StringComparer.Ordinal);
        Dictionary<string, DominioDeValores> dominios = new(DominiosDinamicos, StringComparer.Ordinal);
        foreach (string codigo in codigos)
        {
            dominios[codigo] = DominioDeValores.PorFormato(static _ => true);
        }

        return this with { DominiosDinamicos = dominios, DadosDeModalidadeSemConferenciaDeValor = codigos };
    }

    /// <summary>
    /// O contexto do catálogo lido para o processo: o domínio dos dados categóricos cuja fonte é o
    /// processo vem dele mesmo, nunca de um catálogo global.
    /// </summary>
    public static ContextoDoCatalogo De(ProcessoSeletivo processo, IReadOnlyList<DadoCandidatoView> catalogo, IReadOnlyDictionary<string, string>? descricoesDasModalidades = null) => new(
        catalogo.ToDictionary(static f => f.Codigo, StringComparer.Ordinal),
        VocabularioDeDados.ParaRegras(catalogo),
        VocabularioDeDados.Descritores(catalogo),
        VocabularioDeDados.DominiosDinamicos(processo, catalogo, descricoesDasModalidades));

    /// <summary>O formato da resposta do dado no catálogo, em código; nulo quando o dado não é de texto ou não é conhecido.</summary>
    public string? FormatoDoDado(string? codigo) =>
        codigo is { } chave && Dados.TryGetValue(chave, out DadoCandidatoView? dado) ? dado.Formato?.Codigo : null;
}
