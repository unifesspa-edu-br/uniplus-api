namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere as citações da cópia sem alterar o processo ou a cópia.</summary>
public static class ConferenciaDasCitacoesDaCopiaDoModelo
{
    /// <summary>Devolve as recusas de código repetido e das citações que podem ser conferidas na cópia.</summary>
    public static RecusasDaCopiaDoModelo Conferir(ConfiguracaoDeclarada configuracao, CopiaDeModeloDeFormulario copia, IReadOnlySet<string> dadosRecusados)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(copia);
        ArgumentNullException.ThrowIfNull(dadosRecusados);
        if (configuracao.Coleta.FormularioDe(copia.Formulario) is not { } existente) return new([], []);
        Result<FormularioProcesso> novo = FormularioProcesso.Criar(existente.Declarado, configuracao.CronogramaLido(), copia.Conteudo.Titulo, copia.Conteudo.Paginas, copia.Origem);
        if (novo.IsFailure) return new([], []);
        ConferenciaDaCopia conferencia = AplicacaoDeModeloDeFormulario.Conferir(configuracao, copia, novo.Value!, existente);
        return new([.. conferencia.Erros.Where(RegrasDosFormularios.EhRecusaDeCodigoRepetido)],
            [.. conferencia.Citacoes.Where(e => e.Origem is null || !dadosRecusados.Contains(e.Origem))]);
    }
}

/// <summary>Recusas de códigos repetidos e citações da cópia.</summary>
public sealed record RecusasDaCopiaDoModelo(IReadOnlyList<FieldError> CodigosRepetidos, IReadOnlyList<FieldError> Citacoes);
