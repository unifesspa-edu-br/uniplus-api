namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

internal sealed class AvaliadorDoItem
{
    private readonly string _paginaCodigo;
    private readonly bool _paginaConcluida;
    private readonly ContextoDaResposta _contexto;
    private readonly DefinicaoItem _item;
    private readonly Ternario _visivel;
    private readonly Ternario _obrigatorio;
    private readonly OpcoesVigentes? _opcoes;

    internal AvaliadorDoItem(string paginaCodigo, bool paginaConcluida, ContextoDaResposta contexto,
        DefinicaoItem item, Ternario visibilidadeHerdada)
    {
        _paginaCodigo = paginaCodigo;
        _paginaConcluida = paginaConcluida;
        _contexto = contexto;
        _item = item;
        _visivel = AvaliadorFormulario.E(visibilidadeHerdada, item.Exibicao?.Avaliar(contexto.Dados) ?? Ternario.Verdadeiro);
        _obrigatorio = AvaliadorFormulario.ObrigatorioSeVisivel(_visivel, item.Obrigatoriedade, contexto.Dados);
        _opcoes = _visivel == Ternario.Falso ? null : item.OpcoesVigentes(contexto.Dados);
    }

    internal (DadoResolvido Dado, AvaliacaoItem Avaliacao) Avaliar(JsonElement? resposta)
    {
        if (_visivel == Ternario.Falso)
        {
            return Resultado(DadoResolvido.NaoAplicavel(), []);
        }
        if (_visivel == Ternario.Indeterminado)
        {
            return Resultado(DadoResolvido.Indeterminado(), []);
        }
        return AvaliarResposta(resposta);
    }

    private (DadoResolvido Dado, AvaliacaoItem Avaliacao) AvaliarResposta(JsonElement? resposta)
    {
        if (resposta is { } respondida && !RespostaDeCampo.EstaVazia(respondida))
        {
            return ConferirResposta(respondida);
        }
        return ResultadoSemResposta([]);
    }

    private (DadoResolvido Dado, AvaliacaoItem Avaliacao) ConferirResposta(JsonElement resposta)
    {
        ConferenciaDaResposta conferencia = _item.ConferirResposta(resposta, _contexto);
        return conferencia.Violadas.Count == 0
            ? Resultado(conferencia.Indeterminada ? DadoResolvido.Indeterminado() : DadoResolvido.Resolvido(resposta), [])
            : ResultadoSemResposta(conferencia.Violadas);
    }

    private (DadoResolvido Dado, AvaliacaoItem Avaliacao) ResultadoSemResposta(IReadOnlyList<RestricaoValor> violadas)
    {
        DadoResolvido semResposta = RespostaDeCampo.EstadoSemResposta(_obrigatorio, _paginaConcluida) == EstadoDado.NaoInformado
            ? DadoResolvido.NaoInformado() : DadoResolvido.Indeterminado();
        return Resultado(semResposta, violadas);
    }

    private (DadoResolvido Dado, AvaliacaoItem Avaliacao) Resultado(DadoResolvido dado, IReadOnlyList<RestricaoValor> violadas) =>
        (dado, new AvaliacaoItem(_item.DadoCodigo, _paginaCodigo, _visivel, _obrigatorio, violadas, _item.Impedido(dado, _contexto.Dados), _opcoes));
}
