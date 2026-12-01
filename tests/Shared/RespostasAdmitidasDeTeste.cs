namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class RespostasAdmitidasDeTeste
{
    public static RespostasAdmitidas ComFormularioDoCpf() => new(
        new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal),
        new HashSet<string>(StringComparer.Ordinal),
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
        new HashSet<Guid>(),
        new Dictionary<TermoNoFormulario, TermoAdmitido>(),
        new FormulariosDasRespostas(
            [new(ConjuntoBasicoDaInscricao.Cpf, "INSCRICAO")], [], [new("INSCRICAO", "INSCRICAO")]));
}
