namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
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

    public static IReadOnlyList<FieldError> Conferir(ConhecimentoDosFatos conhecimento, IReadOnlyList<RepeticaoDaExigencia> repeticoes)
    {
        ArgumentNullException.ThrowIfNull(conhecimento);
        ArgumentNullException.ThrowIfNull(repeticoes);

        return [.. repeticoes.SelectMany(repeticao => CausasDaRepeticao(conhecimento, repeticao)
            .Select(causa => new FieldError($"{repeticao.Caminho}.{CampoDaRepeticao}", causa)))];
    }

    private static IEnumerable<DomainError> CausasDaRepeticao(ConhecimentoDosFatos conhecimento, RepeticaoDaExigencia repeticao)
    {
        GrupoDoGrafo? grupo = conhecimento.Coletas.SelectMany(static coleta => coleta.Grupos)
            .FirstOrDefault(candidato => string.Equals(candidato.Codigo, repeticao.Grupo, StringComparison.Ordinal));
        if (grupo is null)
        {
            return [new DomainError(ValidadorRepeticaoPorGrupo.GrupoInexistente, "O grupo de repetição informado não existe nos formulários do processo. Escolha um grupo existente ou retire a repetição.")];
        }

        return repeticao.Formulario is { } formulario && repeticao.FaseId is { } fase && conhecimento.PontoDaExigencia(formulario, fase) is { } ponto
            ? grupo.Subitens.Select(campo => CausaDoCampo(conhecimento, campo.FatoCodigo, ponto)).OfType<DomainError>()
            : [];
    }

    private static DomainError? CausaDoCampo(ConhecimentoDosFatos conhecimento, string campo, PontoDeUso ponto) =>
        (conhecimento.RecusaDaFaseNaExigencia(campo, ponto) ?? conhecimento.NaExigencia(campo, ponto).Recusa) is { } recusa
            ? recusa with { Message = $"O campo '{campo}' do grupo repetível: {recusa.Message}" }
            : null;
}
