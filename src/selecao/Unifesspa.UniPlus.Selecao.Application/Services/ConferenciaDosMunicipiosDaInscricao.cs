namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Errors;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A conferência no Geo dos municípios que o candidato respondeu: o município existe e é da UF que a restrição de
/// municípios da UF do campo cita. Confere só o município de campo que a avaliação deu como aplicável — o de campo oculto é
/// descartado no envio, sem recusa —, no nível superior e nos subitens de grupo. A UF vem da avaliação, e por isso a
/// conferência roda depois dela; o município de campo cuja UF a avaliação não resolveu não é conferido, porque o campo
/// já tem recusa.
/// </summary>
public sealed class ConferenciaDosMunicipiosDaInscricao(IConferenciaEnderecoGeo conferencia)
{
    /// <param name="camposRecusados">Os campos que já têm recusa: o município deles não é conferido.</param>
    public async Task<ResultadoDaConferenciaDosMunicipios> ConferirAsync(
        DefinicaoFormulario definicao,
        RespostasAdmitidas admitidas,
        AvaliacaoFormulario avaliacao,
        IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos,
        IReadOnlySet<string> camposRecusados,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definicao);
        ArgumentNullException.ThrowIfNull(admitidas);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(camposRecusados);
        ArgumentNullException.ThrowIfNull(conferencia);

        Dictionary<string, string> ufDoMunicipio = UfDeCadaCampoDeMunicipio(definicao, admitidas);
        ApuracaoDosMunicipios apuracao = new(conferencia, camposRecusados);

        await apuracao.ConferirItensAsync(avaliacao, respostas, ufDoMunicipio, cancellationToken).ConfigureAwait(false);
        await apuracao.ConferirGruposAsync(avaliacao, grupos, ufDoMunicipio, cancellationToken).ConfigureAwait(false);
        return apuracao.Resultado();
    }

    /// <summary>
    /// O dado da UF de cada campo de município: a restrição de municípios da UF é obrigatória em todo campo de município,
    /// no nível superior e nos subitens de grupo.
    /// </summary>
    private static Dictionary<string, string> UfDeCadaCampoDeMunicipio(DefinicaoFormulario definicao, RespostasAdmitidas admitidas)
    {
        Dictionary<string, string> ufDoMunicipio = new(StringComparer.Ordinal);
        foreach (DefinicaoItem item in definicao.Paginas.SelectMany(static e => e.Itens.Concat(e.Grupos.SelectMany(static g => g.Subitens))))
        {
            if (admitidas.Definicoes.TryGetValue(item.DadoCodigo, out DefinicaoDaResposta? definicaoDaResposta) && definicaoDaResposta.EhMunicipio
                && item.Restricoes.OfType<MunicipiosDaUf>().FirstOrDefault() is { } daUf)
            {
                ufDoMunicipio[item.DadoCodigo] = daUf.DadoUf;
            }
        }

        return ufDoMunicipio;
    }

    private sealed class ApuracaoDosMunicipios(IConferenciaEnderecoGeo conferencia, IReadOnlySet<string> camposRecusados)
    {
        private readonly List<FieldError> _recusas = [];
        private readonly Dictionary<string, string> _nomes = new(StringComparer.Ordinal);
        private readonly Dictionary<(string Codigo, string Uf), Result<string>> _conferidos = [];

        public DomainError? GeoIndisponivel { get; private set; }

        public ResultadoDaConferenciaDosMunicipios Resultado() => new(_recusas, _nomes, GeoIndisponivel);

        public async Task ConferirItensAsync(
            AvaliacaoFormulario avaliacao, IReadOnlyDictionary<string, JsonElement> respostas,
            Dictionary<string, string> ufDoMunicipio, CancellationToken cancellationToken)
        {
            foreach (AvaliacaoItem item in avaliacao.Itens.Where(i => ufDoMunicipio.ContainsKey(i.DadoCodigo)))
            {
                await ConferirAsync(item.DadoCodigo, respostas, avaliacao.Dados, avaliacao.Dados,
                    ufDoMunicipio[item.DadoCodigo], cancellationToken).ConfigureAwait(false);
            }
        }

        public async Task ConferirGruposAsync(
            AvaliacaoFormulario avaliacao, IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos,
            Dictionary<string, string> ufDoMunicipio, CancellationToken cancellationToken)
        {
            foreach (AvaliacaoGrupo grupo in avaliacao.Grupos.Where(g => g.Estado != EstadoDado.NaoAplicavel && grupos.ContainsKey(g.Codigo)))
            {
                Dictionary<string, OcorrenciaDeGrupoInscricao> respondidas = [];
                foreach (OcorrenciaDeGrupoInscricao respondida in grupos[grupo.Codigo])
                {
                    respondidas.TryAdd(respondida.Id, respondida);
                }
                await ConferirOcorrenciasAsync(grupo, respondidas, avaliacao.Dados, ufDoMunicipio, cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task ConferirOcorrenciasAsync(
            AvaliacaoGrupo grupo, Dictionary<string, OcorrenciaDeGrupoInscricao> respondidas,
            IReadOnlyDictionary<string, DadoResolvido> dadosDoCandidato, Dictionary<string, string> ufDoMunicipio, CancellationToken cancellationToken)
        {
            foreach (AvaliacaoOcorrencia ocorrencia in grupo.Ocorrencias.Where(o => respondidas.ContainsKey(o.Id)))
            {
                foreach (AvaliacaoItem item in ocorrencia.Itens.Where(i => ufDoMunicipio.ContainsKey(i.DadoCodigo)))
                {
                    await ConferirAsync(item.DadoCodigo, respondidas[ocorrencia.Id].Respostas, ocorrencia.Dados, dadosDoCandidato,
                        ufDoMunicipio[item.DadoCodigo], cancellationToken, caminho: $"{grupo.Codigo}.{ocorrencia.Id}").ConfigureAwait(false);
                }
            }
        }

        /// <summary>Confere o município do campo; com o Geo já fora do ar, as demais conferências não valem a espera.</summary>
        public async Task ConferirAsync(
            string dadoCodigo,
            IReadOnlyDictionary<string, JsonElement> respostasDoEscopo,
            IReadOnlyDictionary<string, DadoResolvido> dadosDoEscopo,
            IReadOnlyDictionary<string, DadoResolvido> dadosDoCandidato,
            string dadoDaUf,
            CancellationToken cancellationToken,
            string? caminho = null)
        {
            string campo = caminho is null ? dadoCodigo : $"{caminho}.{dadoCodigo}";
            if (GeoIndisponivel is not null || camposRecusados.Contains(campo)
                || MunicipioConferivel(dadoCodigo, respostasDoEscopo, dadosDoEscopo) is not { } codigo
                || UfResolvida(dadoDaUf, dadosDoEscopo, dadosDoCandidato) is not { } uf)
            {
                return;
            }
            Result<string> conferido = await MunicipioConferidoAsync(codigo, uf, cancellationToken).ConfigureAwait(false);
            Registrar(codigo, campo, conferido);
        }

        private static string? MunicipioConferivel(
            string dadoCodigo, IReadOnlyDictionary<string, JsonElement> respostas, IReadOnlyDictionary<string, DadoResolvido> dados) =>
            dados.TryGetValue(dadoCodigo, out DadoResolvido? dado) && dado.Estado != EstadoDado.NaoAplicavel
                && respostas.TryGetValue(dadoCodigo, out JsonElement resposta) ? ValorDeMunicipio.Codigo(resposta) : null;

        private async Task<Result<string>> MunicipioConferidoAsync(string codigo, string uf, CancellationToken cancellationToken)
        {
            if (!_conferidos.TryGetValue((codigo, uf), out Result<string>? conferido))
            {
                conferido = await conferencia.ConferirMunicipioAsync(codigo, uf, cancellationToken).ConfigureAwait(false);
                _conferidos[(codigo, uf)] = conferido;
            }
            return conferido;
        }

        private void Registrar(string codigo, string campo, Result<string> conferido)
        {
            if (conferido.IsSuccess)
            {
                _nomes[codigo] = conferido.Value!;
            }
            else if (conferido.Error!.Code == ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel)
            {
                GeoIndisponivel = conferido.Error;
            }
            else
            {
                _recusas.Add(new FieldError(campo, conferido.Error));
            }
        }

        private static string? UfResolvida(
            string dadoDaUf, IReadOnlyDictionary<string, DadoResolvido> dadosDoEscopo, IReadOnlyDictionary<string, DadoResolvido> dadosDoCandidato) =>
            (dadosDoEscopo.TryGetValue(dadoDaUf, out DadoResolvido? doEscopo) ? doEscopo : dadosDoCandidato.GetValueOrDefault(dadoDaUf))
                is { Estado: EstadoDado.Resolvido, Valor: { ValueKind: JsonValueKind.String } valor }
                ? valor.GetString()
                : null;
    }
}

/// <summary>
/// O que a conferência dos municípios apurou: as recusas por campo, o nome que o Geo deu a cada município conferido, pelo
/// código, e o erro do Geo quando ele ficou fora do ar.
/// </summary>
public sealed record ResultadoDaConferenciaDosMunicipios(
    IReadOnlyList<FieldError> Recusas, IReadOnlyDictionary<string, string> Nomes, DomainError? GeoIndisponivel);
