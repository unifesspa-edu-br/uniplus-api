namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere as citações da cópia sem alterar o processo ou a cópia.</summary>
public static class ConferenciaDasCitacoesDaCopiaDoModelo
{
    /// <summary>Retorna as recusas das citações que podem ser conferidas na cópia.</summary>
    public static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, IReadOnlySet<string> dadosRecusados)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(copia);
        ArgumentNullException.ThrowIfNull(dadosRecusados);
        if (configuracao.Coleta.FormularioDe(copia.Formulario) is not { } existente) return [];
        Result<FormularioProcesso> novo = FormularioProcesso.Criar(existente.Declarado, configuracao.CronogramaLido(), copia.Conteudo.Titulo, copia.Conteudo.Paginas, copia.Origem);
        if (novo.IsFailure) return [];
        HashSet<string> daCopia = new(copia.Conteudo.Itens.Select(static i => i.DadoCodigo), StringComparer.Ordinal);
        return new EstadoFinalDaCopia(configuracao, copia, existente, daCopia, dadosRecusados).RecusasDasCitacoes(novo.Value!);
    }
}
