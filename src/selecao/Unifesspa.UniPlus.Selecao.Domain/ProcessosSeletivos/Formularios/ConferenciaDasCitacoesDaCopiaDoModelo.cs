namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere as citações da cópia sem alterar o processo ou a cópia.</summary>
public static class ConferenciaDasCitacoesDaCopiaDoModelo
{
    /// <summary>Devolve os erros da cópia e as citações que podem ser conferidas.</summary>
    internal static RecusasDaCopiaDoModelo Conferir(ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, ColetaEnviada enviada, IReadOnlySet<string> dadosRecusados, IReadOnlyList<PaginaDoFormulario?> paginas)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(copia);
        ArgumentNullException.ThrowIfNull(dadosRecusados);
        if (configuracao.Coleta.FormularioDe(copia.Formulario) is not { } existente) return new([], []);
        ConferenciaDaCopia conferencia = AplicacaoDeModeloDeFormulario.ConferirProposta(configuracao, copia, existente, enviada, dadosRecusados, paginas);
        return new(conferencia.Erros, conferencia.Citacoes);
    }
}

/// <summary>Erros e citações da cópia.</summary>
public sealed record RecusasDaCopiaDoModelo(IReadOnlyList<FieldError> Erros, IReadOnlyList<FieldError> Citacoes);
