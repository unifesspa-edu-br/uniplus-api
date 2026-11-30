namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

internal sealed class AvaliadorDaOcorrencia
{
    private readonly string _paginaCodigo;
    private readonly bool _paginaConcluida;
    private readonly DateOnly? _diaDoEnvio;
    private readonly OcorrenciaRespondida _ocorrencia;
    private readonly Dictionary<string, DadoResolvido> _contexto;
    private readonly Dictionary<string, DadoResolvido> _dados = new(StringComparer.Ordinal);
    private readonly List<AvaliacaoItem> _itens = [];

    internal AvaliadorDaOcorrencia(string paginaCodigo, bool paginaConcluida, ContextoDaResposta contexto,
        OcorrenciaRespondida ocorrencia)
    {
        _paginaCodigo = paginaCodigo;
        _paginaConcluida = paginaConcluida;
        _diaDoEnvio = contexto.DiaDoEnvio;
        _ocorrencia = ocorrencia;
        _contexto = new(contexto.Dados, StringComparer.Ordinal);
    }

    internal AvaliacaoOcorrencia Avaliar(IEnumerable<DefinicaoItem> subitens)
    {
        foreach (DefinicaoItem subitem in subitens)
        {
            AvaliarSubitem(subitem);
        }
        EstadoDado estado = _dados.Values.Any(static dado => dado.Estado == EstadoDado.Indeterminado) ? EstadoDado.Indeterminado : EstadoDado.Resolvido;
        return new AvaliacaoOcorrencia(_ocorrencia.Id, _itens, _dados, estado);
    }

    private void AvaliarSubitem(DefinicaoItem subitem)
    {
        JsonElement? resposta = _ocorrencia.Respostas.TryGetValue(subitem.DadoCodigo, out JsonElement valor) ? valor : null;
        AvaliadorDoItem avaliadorDoItem = new(_paginaCodigo, _paginaConcluida, new ContextoDaResposta(_contexto, _diaDoEnvio), subitem, Ternario.Verdadeiro);
        (DadoResolvido dado, AvaliacaoItem avaliacao) = avaliadorDoItem.Avaliar(resposta);
        _contexto[subitem.DadoCodigo] = dado;
        _dados[subitem.DadoCodigo] = dado;
        _itens.Add(avaliacao);
    }
}
