namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Se a publicação de um item do edital exige o cálculo da classificação feito pelo sistema.</summary>
public abstract record ExigenciaDoCalculoNaPublicacao
{
    private protected ExigenciaDoCalculoNaPublicacao()
    {
    }
}

/// <summary>O item não decide a classificação.</summary>
public sealed record ItemSemExigenciaDeCalculo : ExigenciaDoCalculoNaPublicacao;

/// <summary>A publicação é recusada: falta declarar como as vagas são preenchidas.</summary>
/// <param name="Recusas">Todas as causas da recusa.</param>
public sealed record ConfiguracaoIncompletaParaPublicar(IReadOnlyList<DomainError> Recusas) : ExigenciaDoCalculoNaPublicacao;

/// <summary>O sistema não sabe calcular esta classificação, e o resultado pode ser publicado sem o cálculo.</summary>
/// <param name="Causas">Todas as causas, na ordem: classificação importada, regras sem cálculo e homologação das inscrições.</param>
public sealed record ResultadoSemCalculoNoSistema(IReadOnlyList<DomainError> Causas) : ExigenciaDoCalculoNaPublicacao;

/// <summary>O resultado publicado tem de ser o do cálculo do sistema.</summary>
public sealed record CalculoExigido : ExigenciaDoCalculoNaPublicacao;
