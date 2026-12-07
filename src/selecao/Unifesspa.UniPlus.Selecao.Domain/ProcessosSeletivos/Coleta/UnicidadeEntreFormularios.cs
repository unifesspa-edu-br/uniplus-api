namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record UnicidadeEntreFormularios(
    ConfiguracaoDeclarada configuracao, FormularioProcesso formulario,
    ColetaEnviada enviada)
{
    internal IReadOnlyList<FieldError> ConferirCodigos()
    {
        HashSet<string> deOutros = new(configuracao.Coleta.Campos.Where(DeOutroFormulario).Select(static f => f.DadoCodigo)
            .Concat(GruposDeOutros.Select(static g => g.Codigo)), StringComparer.Ordinal);
        HashSet<string> gruposDeOutros = new(GruposDeOutros.Select(static g => g.Codigo), StringComparer.Ordinal);
        return [.. OcorrenciasDosGrupos().Where(p => deOutros.Contains(p.Codigo))
            .Concat(OcorrenciasDosCampos().Where(p => gruposDeOutros.Contains(p.Codigo)))
            .Select(static p => new FieldError(p.Caminho, CodigoDeOutroFormulario(p.Codigo)))];
    }

    private IEnumerable<GrupoColetado> GruposDeOutros => configuracao.Coleta.GruposColetados.Where(g => g.FormularioId != formulario.Id);

    private bool DeOutroFormulario(DadoColetado dado) => dado.FormularioId != formulario.Id;

    internal static DomainError CodigoDeOutroFormulario(string codigo) => new(
        DadoColetadoErrorCodes.DadoDuplicado, $"O código '{codigo}' já é usado por um dado ou grupo de outro formulário do processo.");

    internal IReadOnlyList<FieldError> ConferirProdutor() =>
        [.. configuracao.Coleta.Campos.Where(DeOutroFormulario).DistinctBy(static f => f.DadoCodigo, StringComparer.Ordinal)
            .SelectMany(f => OcorrenciasDosCampos().Where(p => p.Codigo == f.DadoCodigo).Select(p => RecusaDoProdutor(f, p.Caminho)))];

    private FieldError RecusaDoProdutor(DadoColetado produzido, string? caminho)
    {
        string outro = configuracao.Coleta.CodigoDoDono(produzido) ?? string.Empty;
        return new FieldError(caminho, new DomainError(DadoColetadoErrorCodes.DadoDuplicado,
            configuracao.EhDaInscricao(formulario.Declarado) && ConjuntoBasicoDaInscricao.Dados.Contains(produzido.DadoCodigo)
                ? $"O dado '{produzido.DadoCodigo}' é dos dados básicos do candidato, que o formulário de inscrição coleta; tire-o do formulário de {outro} antes."
                : $"O dado '{produzido.DadoCodigo}' já é coletado pelo formulário de {outro}."));
    }

    private IEnumerable<(string Codigo, string? Caminho)> OcorrenciasDosCampos() => enviada.Posicoes.OcorrenciasDosCampos(enviada);

    private IEnumerable<(string Codigo, string? Caminho)> OcorrenciasDosGrupos() => enviada.Posicoes.OcorrenciasDosGrupos(enviada);
}
