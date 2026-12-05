namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Enums;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using ValueObjects;

/// <summary>
/// O que se conhece na fase da inscrição: os dados que os formulários das fases até ela perguntam, o que se deriva direta ou encadeadamente
/// desses dados e o que chega de fora como dado conhecido.
/// </summary>
internal sealed class ConhecimentoAteAInscricao
{
    private readonly ProducaoDasPaginas _ateAInscricao;
    private readonly IReadOnlyDictionary<string, DadoResolvido> _dadosConhecidos;

    private ConhecimentoAteAInscricao(ProducaoDasPaginas ateAInscricao, IReadOnlyDictionary<string, DadoResolvido> dadosConhecidos)
    {
        _ateAInscricao = ateAInscricao;
        _dadosConhecidos = dadosConhecidos;
    }

    internal static ConhecimentoAteAInscricao De(
        ConfiguracaoAvaliavel configuracao,
        IReadOnlyList<CodigoDoFormulario> formulariosAteAInscricao,
        IReadOnlyDictionary<string, DadoResolvido> dadosConhecidos) =>
        new(
            ProducaoDasPaginas.De(
                configuracao.Definicao,
                configuracao.Definicao.Paginas.Where(e => formulariosAteAInscricao.Any(f => DefinicaoDoProcesso.EhDoFormulario(e.Codigo, f)))),
            dadosConhecidos);

    internal bool ConheceOGrupo(string? grupoRepetido) =>
        grupoRepetido is null || _ateAInscricao.Grupos.Contains(grupoRepetido);

    internal bool ConheceODado(string dado) =>
        _ateAInscricao.Fechamento([dado]).Pressupostos.All(ConhecePressuposto);

    private bool ConhecePressuposto(string dado) =>
        ProduzidoOuConhecido(dado) || (DerivadosDoSistema.Dependencias.TryGetValue(dado, out IReadOnlyList<string>? dependencias)
            && dependencias.All(ConheceODado));

    private bool ProduzidoOuConhecido(string dado) => _ateAInscricao.Produzidos.Contains(dado) || _dadosConhecidos.ContainsKey(dado);
}
