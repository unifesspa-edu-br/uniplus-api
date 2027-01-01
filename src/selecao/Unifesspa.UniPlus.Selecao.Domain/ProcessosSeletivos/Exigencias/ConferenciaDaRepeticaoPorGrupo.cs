namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// A exigência que repete por grupo nomeia um grupo repetível coletado por algum formulário do processo, e todos os campos do grupo são
/// conhecidos no formulário que entrega a exigência, até a fase dela (UNI-REQ-0069, UNI-REQ-0146). Cada exigência traz todas as causas,
/// na ordem: o grupo inexistente, que dispensa as demais; um dado desconhecido por campo do grupo, na ordem dos campos. Todas apontam o
/// campo da repetição na exigência.
/// </summary>
public static class ConferenciaDaRepeticaoPorGrupo
{
    private const string CampoDaRepeticao = "grupoDoFormularioParaRepeticao";

    public static IReadOnlyList<FieldError> Conferir(ConhecimentoDosDados conhecimento, IReadOnlyList<RepeticaoDaExigencia> repeticoes)
    {
        ArgumentNullException.ThrowIfNull(conhecimento);
        ArgumentNullException.ThrowIfNull(repeticoes);

        return [.. repeticoes.SelectMany(repeticao => CausasDaRepeticao(conhecimento, repeticao)
            // a regra que a leitura retirou entra com caminho de ponteiro; a aceita, com o caminho do pedido.
            .Select(causa => new FieldError($"{repeticao.Caminho}{(repeticao.Caminho[0] == '/' ? "/" : ".")}{CampoDaRepeticao}", causa)))];
    }

    /// <summary>Se alguma repetição cita grupo que o documento enviou e a leitura não adotou: o item do painel não pode aparecer cumprido.</summary>
    internal static bool AlgumaCitaGrupoNaoLido(ConhecimentoDosDados conhecimento, IReadOnlyList<RepeticaoDaExigencia> repeticoes) =>
        repeticoes.Any(repeticao => GrupoComOCodigo(conhecimento, repeticao.Grupo) is null && conhecimento.Origem.GrupoEnviadoSemAdocao(repeticao.Grupo));

    private static IEnumerable<DomainError> CausasDaRepeticao(ConhecimentoDosDados conhecimento, RepeticaoDaExigencia repeticao)
    {
        GrupoDoGrafo? grupo = GrupoComOCodigo(conhecimento, repeticao.Grupo);
        if (grupo is null)
        {
            return conhecimento.Origem.GrupoEnviadoSemAdocao(repeticao.Grupo)
                ? []   // a causa é a do grupo ou do formulário recusado
                : [new DomainError(ValidadorRepeticaoPorGrupo.GrupoInexistente, "O grupo de repetição informado não existe nos formulários do processo. Escolha um grupo existente ou retire a repetição.")];
        }

        return repeticao.Formulario is { } formulario && repeticao.FaseId is { } fase && conhecimento.PontoDaExigencia(formulario, fase) is { } ponto
            ? grupo.Subitens.Select(campo => CausaDoCampo(conhecimento, campo.DadoCodigo, ponto)).OfType<DomainError>()
            : [];
    }

    private static GrupoDoGrafo? GrupoComOCodigo(ConhecimentoDosDados conhecimento, string codigo) =>
        conhecimento.Coletas.SelectMany(static coleta => coleta.Grupos)
            .FirstOrDefault(candidato => string.Equals(candidato.Codigo, codigo, StringComparison.Ordinal));

    private static DomainError? CausaDoCampo(ConhecimentoDosDados conhecimento, string campo, PontoDeUso ponto) =>
        (conhecimento.RecusaDaFaseNaExigencia(campo, ponto) ?? conhecimento.NaExigencia(campo, ponto).Recusa) is { } recusa
            ? recusa with { Message = $"O campo '{campo}' do grupo repetível: {recusa.Message}" }
            : null;
}
