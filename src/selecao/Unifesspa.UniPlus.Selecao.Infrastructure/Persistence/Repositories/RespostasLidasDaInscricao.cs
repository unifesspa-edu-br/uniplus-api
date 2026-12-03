namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Collections.Frozen;
using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Onde a leitura de uma inscrição deposita as respostas, cada uma no lugar que a linha manda: as informadas da raiz, as
/// derivadas, as de cada ocorrência de grupo — e a definição de cada dado, que a primeira linha lida do dado decide.
/// </summary>
internal sealed class RespostasLidasDaInscricao
{
    private readonly Dictionary<string, DateOnly> _datas = new(StringComparer.Ordinal);
    private readonly Dictionary<string, JsonElement> _informadas = new(StringComparer.Ordinal);
    private readonly Dictionary<string, JsonElement> _derivadas = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DefinicaoDaResposta> _definicoes = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, Dictionary<string, JsonElement>> _porOcorrencia;
    private readonly Dictionary<Guid, Dictionary<string, JsonElement>> _calculadasPorOcorrencia;
    private readonly IReadOnlyList<OcorrenciaDeGrupoDaInscricaoRecord> _ocorrencias;

    public RespostasLidasDaInscricao(IReadOnlyList<OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias)
    {
        ArgumentNullException.ThrowIfNull(ocorrencias);

        _ocorrencias = ocorrencias;
        _porOcorrencia = ocorrencias.ToDictionary(
            static o => o.Id, static _ => new Dictionary<string, JsonElement>(StringComparer.Ordinal));
        _calculadasPorOcorrencia = ocorrencias.ToDictionary(
            static o => o.Id, static _ => new Dictionary<string, JsonElement>(StringComparer.Ordinal));
    }

    private readonly Dictionary<(Guid Pessoa, string Codigo), DateOnly> _referencias = [];
    public DateOnly? ReferenciaDaFaixaEtaria { get; private set; }

    public IReadOnlyDictionary<string, DateOnly> DatasDeReferencia => _datas;

    public void AcrescentarData(string codigo, DateOnly data) => _datas[codigo] = data;

    public IReadOnlyDictionary<string, JsonElement> Informadas => _informadas;

    public IReadOnlyDictionary<string, JsonElement> Derivadas => _derivadas;

    public IReadOnlyDictionary<string, DefinicaoDaResposta> Definicoes => _definicoes;

    public IReadOnlyDictionary<string, JsonElement> CalculadasDaOcorrencia(Guid ocorrenciaId) => _calculadasPorOcorrencia[ocorrenciaId];

    public void AcrescentarDado(
        Guid? ocorrenciaId, OrigemDaResposta origem, string dadoCodigo, JsonElement valor, DefinicaoDaResposta definicao, DateOnly? referencia = null)
    {
        Destino(ocorrenciaId, origem)[dadoCodigo] = valor;
        if (ocorrenciaId is { } pessoa && referencia is { } dia)
            _referencias[(pessoa, dadoCodigo)] = dia;
        else if (ocorrenciaId is null && dadoCodigo == "FAIXA_ETARIA")
            ReferenciaDaFaixaEtaria = referencia;
        _definicoes.TryAdd(dadoCodigo, definicao);
    }

    public void AcrescentarEndereco(EnderecoDaInscricaoRecord endereco)
    {
        ArgumentNullException.ThrowIfNull(endereco);

        AcrescentarDado(
            endereco.OcorrenciaId,
            endereco.Origem,
            endereco.DadoCodigo,
            EnderecoGravadoDaInscricao.Declarado(endereco).ParaJson(),
            new DefinicaoDaResposta(TipoDoValorDeResposta.Endereco, Multivalorado: false, Identificador: false));
    }

    public Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos() =>
        _ocorrencias
            .OrderBy(static o => o.Ordem)
            .GroupBy(static o => o.GrupoCodigo, StringComparer.Ordinal)
            .ToDictionary(
                static g => g.Key,
                g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)
                    [.. g.Select(o => new OcorrenciaDeGrupoInscricao(o.MembroId, _porOcorrencia[o.Id]) { Calculadas = ComReferencia(o.Id) })],
                StringComparer.Ordinal);

    private FrozenDictionary<string, RespostaCalculadaComData> ComReferencia(Guid pessoa) =>
        _calculadasPorOcorrencia[pessoa].Where(par => _referencias.ContainsKey((pessoa, par.Key)))
            .ToFrozenDictionary(static par => par.Key, par => new RespostaCalculadaComData(par.Value, _referencias[(pessoa, par.Key)]), StringComparer.Ordinal);

    private Dictionary<string, JsonElement> Destino(Guid? ocorrenciaId, OrigemDaResposta origem) =>
        ocorrenciaId is { } id
            ? origem == OrigemDaResposta.Calculada ? _calculadasPorOcorrencia[id] : _porOcorrencia[id]
            : origem == OrigemDaResposta.Calculada ? _derivadas : _informadas;
}
