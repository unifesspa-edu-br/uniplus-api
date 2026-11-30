namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record UnicidadeEntreFormularios(
    ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
    IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos)
{
    internal Result ConferirCodigos()
    {
        HashSet<string> deOutros = new(configuracao.Coleta.Campos.Where(DeOutroFormulario).Select(static f => f.DadoCodigo)
            .Concat(GruposDeOutros.Select(static g => g.Codigo)), StringComparer.Ordinal);
        HashSet<string> gruposDeOutros = new(GruposDeOutros.Select(static g => g.Codigo), StringComparer.Ordinal);
        string? repetido = grupos.Select(static g => g.Codigo).FirstOrDefault(deOutros.Contains)
            ?? dados.Concat(grupos.SelectMany(static g => g.Subitens)).Select(static f => f.DadoCodigo).FirstOrDefault(gruposDeOutros.Contains);
        return repetido is null ? Result.Success() : Result.Failure(CodigoDeOutroFormulario(repetido));
    }

    private IEnumerable<GrupoColetado> GruposDeOutros => configuracao.Coleta.GruposColetados.Where(g => g.FormularioId != formulario.Id);

    private bool DeOutroFormulario(DadoColetado dado) => dado.FormularioId != formulario.Id;

    internal static DomainError CodigoDeOutroFormulario(string codigo) => new(
        DadoColetadoErrorCodes.DadoDuplicado, $"O código '{codigo}' já é usado por um dado ou grupo de outro formulário do processo.");

    internal Result ConferirProdutor()
    {
        HashSet<string> novos = new(dados.Concat(grupos.SelectMany(static g => g.Subitens)).Select(static f => f.DadoCodigo), StringComparer.Ordinal);
        if (configuracao.Coleta.Campos.FirstOrDefault(f => DeOutroFormulario(f) && novos.Contains(f.DadoCodigo)) is not { } produzido)
            return Result.Success();
        string outro = configuracao.Coleta.CodigoDoDono(produzido) ?? string.Empty;
        return Result.Failure(new DomainError(DadoColetadoErrorCodes.DadoDuplicado,
            configuracao.EhDaInscricao(formulario.Declarado) && ConjuntoBasicoDaInscricao.Dados.Contains(produzido.DadoCodigo)
                ? $"O dado '{produzido.DadoCodigo}' é dos dados básicos do candidato, que o formulário de inscrição coleta; tire-o do formulário de {outro} antes."
                : $"O dado '{produzido.DadoCodigo}' já é coletado pelo formulário de {outro}."));
    }
}
