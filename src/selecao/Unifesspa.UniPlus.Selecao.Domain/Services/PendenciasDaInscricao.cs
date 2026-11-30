namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Entities;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

using ValueObjects;

internal sealed class PendenciasDaInscricao
{
    private readonly ConfiguracaoAvaliavel _configuracao;
    private readonly AvaliacaoFormulario _formulario;
    private readonly HashSet<string> _campos;
    private readonly HashSet<string> _grupos;
    private readonly Dictionary<string, AvaliacaoItem> _itemPorDado;
    private readonly Dictionary<string, AvaliacaoGrupo> _grupoPorCodigo;
    private readonly Dictionary<string, DadoColetado> _campoPorDado;
    private readonly Dictionary<string, GrupoColetado> _grupoColetado;

    internal PendenciasDaInscricao(ConfiguracaoAvaliavel configuracao, AvaliacaoFormulario formulario, DependenciasDaAvaliacao dependencias)
    {
        _configuracao = configuracao;
        _formulario = formulario;
        _campos = new(dependencias.Dados, StringComparer.Ordinal);
        _grupos = new(dependencias.Grupos, StringComparer.Ordinal);
        _itemPorDado = formulario.Itens.ToDictionary(static i => i.DadoCodigo, StringComparer.Ordinal);
        _grupoPorCodigo = formulario.Grupos.ToDictionary(static g => g.Codigo, StringComparer.Ordinal);
        HashSet<Guid> formulariosDaInscricao = [.. configuracao.FormulariosQueServemAInscricao.Select(static f => f.Id)];
        _campoPorDado = configuracao.Campos.Where(c => c.FormularioId is { } id && formulariosDaInscricao.Contains(id))
            .ToDictionary(static c => c.DadoCodigo, StringComparer.Ordinal);
        _grupoColetado = configuracao.Grupos.Where(g => g.FormularioId is { } id && formulariosDaInscricao.Contains(id))
            .ToDictionary(static g => g.Codigo, StringComparer.Ordinal);
    }

    internal List<PendenciaDaAvaliacao> Apurar()
    {
        List<PendenciaDaAvaliacao> pendencias = [];
        foreach (DefinicaoPagina pagina in AvaliacaoDaInscricao.PaginasDaInscricao(_configuracao))
        {
            AdicionarCampos(pagina, pendencias);
            AdicionarGrupos(pagina, pendencias);
        }

        return pendencias;
    }

    private void AdicionarCampos(DefinicaoPagina pagina, List<PendenciaDaAvaliacao> pendencias) =>
        pendencias.AddRange(pagina.Itens
            .Where(item => _campos.Contains(item.DadoCodigo) && CampoPendente(item.DadoCodigo))
            .Select(item => _campoPorDado[item.DadoCodigo])
            .Select(static campo => new PendenciaDaAvaliacao(campo.DadoCodigo, campo.Rotulo, campo.PaginaCodigo)));

    private bool CampoPendente(string dadoCodigo) =>
        _itemPorDado.GetValueOrDefault(dadoCodigo) is { Visivel: Ternario.Verdadeiro }
        && _formulario.Dados.GetValueOrDefault(dadoCodigo)?.Estado == EstadoDado.Indeterminado
        && _campoPorDado.ContainsKey(dadoCodigo);

    private void AdicionarGrupos(DefinicaoPagina pagina, List<PendenciaDaAvaliacao> pendencias) =>
        pendencias.AddRange(pagina.Grupos
            .Where(grupo => _grupos.Contains(grupo.Codigo) && GrupoPendente(grupo.Codigo))
            .Select(grupo => _grupoColetado[grupo.Codigo])
            .Select(static coletado => new PendenciaDaAvaliacao(coletado.Codigo, coletado.Rotulo, coletado.PaginaCodigo)));

    private bool GrupoPendente(string codigo) =>
        _grupoPorCodigo.GetValueOrDefault(codigo) is { Visivel: Ternario.Verdadeiro, Estado: EstadoDado.Indeterminado }
        && _grupoColetado.ContainsKey(codigo);
}
