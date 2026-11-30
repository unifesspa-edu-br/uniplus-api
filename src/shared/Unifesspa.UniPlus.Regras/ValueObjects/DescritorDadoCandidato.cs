namespace Unifesspa.UniPlus.Regras.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Metadado mínimo de um dado do candidato (ADR-0111) de que
/// <see cref="Regras.Services.PredicadoDnfValidador"/> precisa para validar uma
/// condição. As regras sobre dados dependem só do Kernel (ADR-0135), então este tipo
/// não conhece <c>Unifesspa.UniPlus.Configuracao.Contracts</c>: quem chama o validador,
/// em cada módulo, mapeia para ele o dado que leu do catálogo (<c>DadoCandidatoView</c>).
/// </summary>
/// <remarks>
/// Só representa dados cujo domínio é genericamente validável por esta
/// Story — <see cref="TipoDominioDado.CategoricoEstatico"/> exige
/// <see cref="ValoresDominio"/> preenchido; um dado categórico de
/// escopo-processo (domínio dinâmico, <c>ValoresDominio</c> nulo no catálogo
/// de origem) não é representável aqui e fica fora do vocabulário fechado
/// desta Story.
/// </remarks>
public sealed record DescritorDadoCandidato
{
    private DescritorDadoCandidato(string codigo, TipoDominioDado tipoDominio, IReadOnlyList<string>? valoresDominio)
    {
        Codigo = codigo;
        TipoDominio = tipoDominio;
        ValoresDominio = valoresDominio;
    }

    public string Codigo { get; }

    public TipoDominioDado TipoDominio { get; }

    public IReadOnlyList<string>? ValoresDominio { get; }

    /// <summary>
    /// Cria o descritor validando a coerência tudo-nulo/domínio-declarado:
    /// <see cref="TipoDominioDado.CategoricoEstatico"/> exige
    /// <see cref="ValoresDominio"/> preenchido; qualquer outro domínio exige
    /// que ele seja nulo/vazio.
    /// </summary>
    public static Result<DescritorDadoCandidato> Criar(
        string codigo, TipoDominioDado tipoDominio, IReadOnlyList<string>? valoresDominio)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        bool exigeDominio = tipoDominio == TipoDominioDado.CategoricoEstatico;
        bool dominioPreenchido = valoresDominio is { Count: > 0 };

        if (exigeDominio != dominioPreenchido)
        {
            return Result<DescritorDadoCandidato>.Failure(new DomainError(
                "DescritorDadoCandidato.DominioIncoerente",
                exigeDominio
                    ? $"O dado '{codigo}' é categórico estático e exige ValoresDominio preenchido."
                    : $"O dado '{codigo}' não é categórico estático — ValoresDominio deve ser nulo."));
        }

        return Result<DescritorDadoCandidato>.Success(new DescritorDadoCandidato(codigo.Trim(), tipoDominio, valoresDominio));
    }
}
