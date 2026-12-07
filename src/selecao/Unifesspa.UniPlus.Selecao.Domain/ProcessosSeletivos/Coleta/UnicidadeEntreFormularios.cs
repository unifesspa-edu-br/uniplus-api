namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record UnicidadeEntreFormularios(
    ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
    IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo> grupos)
{
    internal IReadOnlyList<FieldError> ConferirCodigos()
    {
        HashSet<string> deOutros = new(configuracao.Coleta.Campos.Where(DeOutroFormulario).Select(static f => f.DadoCodigo)
            .Concat(GruposDeOutros.Select(static g => g.Codigo)), StringComparer.Ordinal);
        HashSet<string> gruposDeOutros = new(GruposDeOutros.Select(static g => g.Codigo), StringComparer.Ordinal);
        IEnumerable<string> repetidos = grupos.Select(static g => g.Codigo).Where(deOutros.Contains)
            .Concat(itens.Concat(grupos.SelectMany(static g => g.Subitens)).Select(static f => f.DadoCodigo).Where(gruposDeOutros.Contains));
        return [.. repetidos.Distinct(StringComparer.Ordinal).Select(static codigo => new FieldError(null, CodigoDeOutroFormulario(codigo)))];
    }

    private IEnumerable<GrupoColetado> GruposDeOutros => configuracao.Coleta.GruposColetados.Where(g => g.FormularioId != formulario.Id);

    private bool DeOutroFormulario(DadoColetado dado) => dado.FormularioId != formulario.Id;

    internal static DomainError CodigoDeOutroFormulario(string codigo) => new(
        DadoColetadoErrorCodes.DadoDuplicado, $"O código '{codigo}' já é usado por um dado ou grupo de outro formulário do processo.");

    internal IReadOnlyList<FieldError> ConferirProdutor()
    {
        HashSet<string> novos = new(itens.Concat(grupos.SelectMany(static g => g.Subitens)).Select(static f => f.DadoCodigo), StringComparer.Ordinal);
        return [.. configuracao.Coleta.Campos.Where(f => DeOutroFormulario(f) && novos.Contains(f.DadoCodigo))
            .DistinctBy(static f => f.DadoCodigo, StringComparer.Ordinal).Select(RecusaDoProdutor)];
    }

    private FieldError RecusaDoProdutor(DadoColetado produzido)
    {
        string outro = configuracao.Coleta.CodigoDoDono(produzido) ?? string.Empty;
        return new FieldError(null, new DomainError(DadoColetadoErrorCodes.DadoDuplicado,
            configuracao.EhDaInscricao(formulario.Declarado) && ConjuntoBasicoDaInscricao.Dados.Contains(produzido.DadoCodigo)
                ? $"O dado '{produzido.DadoCodigo}' é dos dados básicos do candidato, que o formulário de inscrição coleta; tire-o do formulário de {outro} antes."
                : $"O dado '{produzido.DadoCodigo}' já é coletado pelo formulário de {outro}."));
    }
}
