namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

internal sealed class ResolucaoDoFormulario
{
    private readonly DefinicaoFormulario _definicao;
    private readonly EntradaAvaliacaoFormulario _entrada;
    private readonly DateOnly? _diaDoEnvio;
    private readonly Dictionary<string, (DefinicaoPagina Pagina, DefinicaoItem Item)> _itens;
    private readonly Dictionary<string, (DefinicaoPagina Pagina, DefinicaoGrupo Grupo)> _grupos;
    private readonly Dictionary<string, DerivacaoDoDado> _derivacoes;
    private readonly Dictionary<string, DefinicaoAgregado> _agregados;
    private readonly Dictionary<string, DadoResolvido> _dados;
    private readonly Dictionary<string, AvaliacaoItem> _avaliacoesDosItens = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AvaliacaoGrupo> _avaliacoesDosGrupos = new(StringComparer.Ordinal);

    internal ResolucaoDoFormulario(DefinicaoFormulario definicao, EntradaAvaliacaoFormulario entrada)
    {
        _definicao = definicao;
        _entrada = entrada;
        _diaDoEnvio = entrada.Envio?.Dia;
        _itens = definicao.ItensDasPaginas().ToDictionary(static par => par.Item.DadoCodigo, StringComparer.Ordinal);
        _grupos = definicao.GruposDasPaginas().ToDictionary(static par => par.Grupo.Codigo, StringComparer.Ordinal);
        _derivacoes = definicao.Derivacoes.ToDictionary(static derivacao => derivacao.CodigoDado, StringComparer.Ordinal);
        _agregados = definicao.Agregados.ToDictionary(static agregado => agregado.Codigo, StringComparer.Ordinal);
        _dados = new(entrada.DadosConhecidos, StringComparer.Ordinal);
    }

    internal void ResolverNaOrdem(OrdemTopologica ordem)
    {
        foreach (string codigo in ordem.Ordem)
        {
            Resolver(codigo);
        }
        foreach (string codigo in ordem.ForaDeOrdem)
        {
            DeixarIndeterminado(codigo);
        }
    }

    private void Resolver(string codigo)
    {
        if (_derivacoes.TryGetValue(codigo, out DerivacaoDoDado? derivacao))
        {
            _dados[codigo] = AvaliadorFormulario.Derivar(derivacao, _dados);
        }
        else if (_agregados.TryGetValue(codigo, out DefinicaoAgregado? agregado))
        {
            _dados[codigo] = AgregadoDeGrupo.Calcular(_avaliacoesDosGrupos[agregado.GrupoCodigo], agregado.DadoDeMembro, agregado.Operacao);
        }
        else
        {
            ResolverColeta(codigo);
        }
    }

    private void ResolverColeta(string codigo)
    {
        if (_grupos.TryGetValue(codigo, out (DefinicaoPagina Pagina, DefinicaoGrupo Grupo) grupo))
        {
            Ternario visibilidadeHerdada = grupo.Pagina.Exibicao?.Avaliar(_dados) ?? Ternario.Verdadeiro;
            AvaliadorDoGrupo avaliador = new(grupo.Grupo, grupo.Pagina.Codigo, _entrada.PaginasConcluidas.Contains(grupo.Pagina.Codigo),
                new ContextoDaResposta(_dados, _diaDoEnvio), visibilidadeHerdada);
            _avaliacoesDosGrupos[codigo] = avaliador.Avaliar(_entrada);
        }
        else
        {
            ResolverItem(codigo);
        }
    }

    private void ResolverItem(string codigo)
    {
        (DefinicaoPagina pagina, DefinicaoItem item) = _itens[codigo];
        Ternario visivel = pagina.Exibicao?.Avaliar(_dados) ?? Ternario.Verdadeiro;
        JsonElement? resposta = _entrada.Respostas.TryGetValue(item.DadoCodigo, out JsonElement valor) ? valor : null;
        AvaliadorDoItem avaliadorDoItem = new(pagina.Codigo, _entrada.PaginasConcluidas.Contains(pagina.Codigo),
            new ContextoDaResposta(_dados, _diaDoEnvio), item, visivel);
        (DadoResolvido dado, AvaliacaoItem avaliacao) = avaliadorDoItem.Avaliar(resposta);
        _dados[codigo] = dado;
        _avaliacoesDosItens[codigo] = avaliacao;
    }

    private void DeixarIndeterminado(string codigo)
    {
        if (_grupos.TryGetValue(codigo, out (DefinicaoPagina Pagina, DefinicaoGrupo Grupo) grupo))
        {
            _avaliacoesDosGrupos[codigo] = new AvaliacaoGrupo(codigo, grupo.Pagina.Codigo, Ternario.Indeterminado,
                Ternario.Indeterminado, EstadoDado.Indeterminado, ContagemValida: true, OcorrenciaDoCandidatoValida: true, []);
            return;
        }
        _dados[codigo] = DadoResolvido.Indeterminado();
        if (_itens.TryGetValue(codigo, out (DefinicaoPagina Pagina, DefinicaoItem Item) item))
        {
            _avaliacoesDosItens[codigo] = new AvaliacaoItem(codigo, item.Pagina.Codigo, Ternario.Indeterminado,
                Ternario.Indeterminado, [], item.Item.Impedimento is null ? Ternario.Falso : Ternario.Indeterminado);
        }
    }

    internal AvaliacaoFormulario Resultado() => new(
        _dados,
        [.. _definicao.ItensDasPaginas().Select(par => _avaliacoesDosItens[par.Item.DadoCodigo])],
        [.. _definicao.Termos.Select(AvaliarTermo)],
        [.. _definicao.GruposDasPaginas().Select(par => _avaliacoesDosGrupos[par.Grupo.Codigo])],
        [.. _definicao.Paginas.Select(pagina => new AvaliacaoPagina(pagina.Codigo, pagina.Exibicao?.Avaliar(_dados) ?? Ternario.Verdadeiro))]);

    private AvaliacaoTermo AvaliarTermo(DefinicaoTermo termo)
    {
        Ternario visivel = termo.Exibicao?.Avaliar(_dados) ?? Ternario.Verdadeiro;
        return new AvaliacaoTermo(termo.Codigo, visivel, AvaliadorFormulario.ObrigatorioSeVisivel(visivel, termo.Obrigatoriedade, _dados));
    }
}
