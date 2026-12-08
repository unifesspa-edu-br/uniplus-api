namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;

internal sealed record ParteParaConferencia(int Posicao, IReadOnlyList<PredicadoNaEntrada> Predicados);

internal sealed record TermoParaConferencia(int Posicao, IReadOnlyList<PredicadoNaEntrada> Predicados, Guid? TermoId, Guid? VersaoId);

internal sealed record DocumentoParaConferencia(LugarDoDocumento Lugar, IReadOnlyList<PredicadoNaEntrada> Predicados, string? DadoPorOpcao);

internal sealed record RegrasDaParteLidas(PredicadoLido Exibicao, PredicadoLido PredicadoDaObrigatoriedade, Obrigatoriedade? Obrigatoriedade);

/// <summary>O lugar do documento no pedido, com os avulsos antes dos de grupo.</summary>
internal readonly record struct LugarDoDocumento(int Posicao, int? Grupo = null)
{
    public (int, int, int) Ordem => Grupo is { } grupo ? (1, grupo, Posicao) : (0, Posicao, 0);

    public string Caminho => Grupo is { } grupo
        ? ConjuntoDeDocumentosDoModelo.CaminhoDoDocumentoDoGrupo(grupo, Posicao)
        : ConjuntoDeDocumentosDoModelo.CaminhoDoDocumento(Posicao);
}
