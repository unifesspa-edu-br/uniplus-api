namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere as citações da cópia sem alterar o processo ou a cópia.</summary>
public static class ConferenciaDasCitacoesDaCopiaDoModelo
{
    /// <summary>Devolve os erros da cópia e as citações que podem ser conferidas.</summary>
    internal static RecusasDaCopiaDoModelo Conferir(ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, ColetaEnviada enviada, IReadOnlySet<string> dadosRecusados)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(copia);
        ArgumentNullException.ThrowIfNull(dadosRecusados);
        if (configuracao.Coleta.FormularioDe(copia.Formulario) is not { } existente) return new([], []);
        Result<FormularioProcesso> novo = FormularioProcesso.Criar(existente.Declarado, configuracao.CronogramaLido(), copia.Conteudo.Titulo, copia.Conteudo.Paginas, copia.Origem);
        if (novo.IsFailure) return new(novo.Errors, []);
        ConferenciaDaCopia conferencia = AplicacaoDeModeloDeFormulario.Conferir(configuracao, copia, novo.Value!, existente, enviada, dadosRecusados);
        return new(conferencia.Erros, conferencia.Citacoes);
    }
}

/// <summary>Erros e citações da cópia.</summary>
public sealed record RecusasDaCopiaDoModelo(IReadOnlyList<FieldError> Erros, IReadOnlyList<FieldError> Citacoes);
