namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

internal sealed class AvaliadorDaOcorrencia
{
    private readonly EntradaAvaliacaoFormulario _entrada;
    private IReadOnlyDictionary<string, RespostaCalculadaComData> _calculadas;
    private readonly string _paginaCodigo;
    private readonly bool _paginaConcluida;
    private readonly DateOnly? _diaDoEnvio;
    private readonly OcorrenciaRespondida _ocorrencia;
    private readonly Dictionary<string, DadoResolvido> _contexto;
    private readonly Dictionary<string, DadoResolvido> _dados = new(StringComparer.Ordinal);
    private readonly List<AvaliacaoItem> _itens = [];

    internal AvaliadorDaOcorrencia(string paginaCodigo, bool paginaConcluida, ContextoDaResposta contexto,
        OcorrenciaRespondida ocorrencia, EntradaAvaliacaoFormulario entrada)
    {
        _entrada = entrada;
        _calculadas = System.Collections.Frozen.FrozenDictionary<string, RespostaCalculadaComData>.Empty;
        _paginaCodigo = paginaCodigo;
        _paginaConcluida = paginaConcluida;
        _diaDoEnvio = contexto.DiaDoEnvio;
        _ocorrencia = ocorrencia;
        _contexto = new(contexto.Dados, StringComparer.Ordinal);
    }

    internal AvaliacaoOcorrencia Avaliar(DefinicaoGrupo grupo)
    {
        bool candidato = grupo.IncluiCandidato && CandidatoComoMembro.EhDoCandidato(_ocorrencia.Respostas);
        foreach (DefinicaoItem subitem in grupo.Subitens)
        {
            AvaliarSubitem(subitem, candidato);
        }
        EstadoDado estado = _dados.Values.Any(static dado => dado.Estado == EstadoDado.Indeterminado) ? EstadoDado.Indeterminado : EstadoDado.Resolvido;
        return new AvaliacaoOcorrencia(_ocorrencia.Id, _itens, _dados, estado) { Calculadas = _calculadas };
    }

    private void AvaliarSubitem(DefinicaoItem subitem, bool candidato)
    {
        JsonElement? resposta = _ocorrencia.Respostas.TryGetValue(subitem.DadoCodigo, out JsonElement valor) ? valor : null;
        bool nascimentoDoCandidato = subitem.DadoCodigo == IdadeDoMembro.Nascimento && candidato;
        AvaliadorDoItem avaliadorDoItem = new(_paginaCodigo, _paginaConcluida, new ContextoDaResposta(_contexto, _diaDoEnvio), subitem, nascimentoDoCandidato ? Ternario.Falso : Ternario.Verdadeiro);
        (DadoResolvido dado, AvaliacaoItem avaliacao) = avaliadorDoItem.Avaliar(resposta);
        _contexto[subitem.DadoCodigo] = dado;
        _dados[subitem.DadoCodigo] = dado;
        _itens.Add(avaliacao);
        if (subitem.DadoCodigo == IdadeDoMembro.Nascimento)
        {
            ResolverIdade(nascimentoDoCandidato ? NascimentoDoCandidato() : dado.Valor);
        }
    }

    private JsonElement? NascimentoDoCandidato() =>
        _contexto.TryGetValue("DATA_NASCIMENTO", out DadoResolvido? nascimento) ? nascimento.Valor : _entrada.Respostas.GetValueOrDefault("DATA_NASCIMENTO");

    private void ResolverIdade(JsonElement? nascimento)
    {
        _calculadas = IdadeDoMembro.Calcular(nascimento is { } resposta ? DiaDoCalendario.Ler(resposta) : null, _entrada.Referencias, _ocorrencia);
        foreach (string codigo in _entrada.Referencias.Keys.Where(IdadeDoMembro.EhCalculado))
        {
            _contexto[codigo] = DadoResolvido.Indeterminado();
        }
        foreach ((string codigo, RespostaCalculadaComData calculada) in _calculadas)
        {
            _dados[codigo] = _contexto[codigo] = DadoResolvido.Resolvido(calculada.Resposta);
        }
    }
}
