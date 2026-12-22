namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Cópia das respostas, dos endereços e dos aceites que estão em preenchimento enviado, como estavam no instante da cópia: a gravação
/// altera as linhas do banco no lugar. O que está em rascunho fica fora.
/// </summary>
internal sealed class ValoresEnviados
{
    private readonly Dictionary<ChaveDaRespostaNoHistorico, ValorEnviado> _porChave = [];

    private ValoresEnviados() { }

    public IReadOnlyDictionary<ChaveDaRespostaNoHistorico, ValorEnviado> PorChave => _porChave;

    /// <param name="pessoas">As pessoas dos grupos a que as linhas podem apontar, com o identificador que a linha guarda.</param>
    public static ValoresEnviados Copiar(LinhasDaInscricao linhas, IEnumerable<OcorrenciaDeGrupoDaInscricaoRecord> pessoas)
    {
        Dictionary<Guid, string> fases = linhas.Preenchimentos.Where(static p => p.Situacao == SituacaoDoPreenchimento.Enviado)
            .ToDictionary(static p => p.Id, static p => p.FaseChave);
        Dictionary<Guid, OcorrenciaDeGrupoDaInscricaoRecord> porId = pessoas.ToDictionary(static p => p.Id);
        ValoresEnviados copia = new();
        foreach (RespostaDaInscricaoRecord linha in linhas.Respostas.Where(r => fases.ContainsKey(r.PreenchimentoId)))
            copia.Acrescentar(linha, fases[linha.PreenchimentoId], Pessoa(porId, linha.OcorrenciaId));
        foreach (EnderecoDaInscricaoRecord linha in linhas.Enderecos.Where(e => fases.ContainsKey(e.PreenchimentoId)))
            copia.Acrescentar(linha, fases[linha.PreenchimentoId], Pessoa(porId, linha.OcorrenciaId));
        foreach (AceiteDaInscricaoRecord linha in linhas.Aceites.Where(a => fases.ContainsKey(a.PreenchimentoId)))
            copia.Acrescentar(linha, fases[linha.PreenchimentoId]);
        return copia;
    }

    private static OcorrenciaDeGrupoDaInscricaoRecord? Pessoa(Dictionary<Guid, OcorrenciaDeGrupoDaInscricaoRecord> porId, Guid? ocorrenciaId) =>
        ocorrenciaId is { } id ? porId[id] : null;

    private void Acrescentar(RespostaDaInscricaoRecord linha, string faseChave, OcorrenciaDeGrupoDaInscricaoRecord? pessoa) =>
        _porChave.Add(new(pessoa?.GrupoCodigo, pessoa?.MembroId, linha.DadoCodigo, linha.Posicao), new()
        {
            PreenchimentoId = linha.PreenchimentoId,
            FaseChave = faseChave,
            OcorrenciaId = linha.OcorrenciaId,
            Origem = linha.Origem,
            Tipo = linha.Tipo,
            EmClaro = linha.ValorCifrado is null ? ValorGravadoDaResposta.LerDaColuna(linha) : null,
            Cifrado = linha.ValorCifrado,
        });

    private void Acrescentar(EnderecoDaInscricaoRecord linha, string faseChave, OcorrenciaDeGrupoDaInscricaoRecord? pessoa) =>
        _porChave.Add(new(pessoa?.GrupoCodigo, pessoa?.MembroId, linha.DadoCodigo, null), new()
        {
            PreenchimentoId = linha.PreenchimentoId,
            FaseChave = faseChave,
            OcorrenciaId = linha.OcorrenciaId,
            Origem = linha.Origem,
            Tipo = TipoDoValorDeResposta.Endereco,
            EmClaro = EnderecoGravadoDaInscricao.Declarado(linha).ParaJson(),
        });

    private void Acrescentar(AceiteDaInscricaoRecord linha, string faseChave) =>
        _porChave.Add(new(null, null, linha.TermoCodigo, null, linha.PreenchimentoId), new()
        {
            PreenchimentoId = linha.PreenchimentoId,
            FaseChave = faseChave,
            Origem = OrigemDaResposta.Informada,
            Tipo = TipoDoValorDeResposta.Aceite,
            EmClaro = JsonSerializer.SerializeToElement(new { versaoId = linha.VersaoId, hashVersao = linha.HashVersao }),
        });
}

/// <summary>Um valor enviado, em claro ou cifrado. É classe, e não <c>record</c>, para que o valor não saia num texto gerado do objeto.</summary>
internal sealed class ValorEnviado
{
    public required Guid PreenchimentoId { get; init; }

    public required string FaseChave { get; init; }

    public Guid? OcorrenciaId { get; init; }

    public required OrigemDaResposta Origem { get; init; }

    public required TipoDoValorDeResposta Tipo { get; init; }

    /// <summary>O valor em JSON; nulo quando ele só existe cifrado.</summary>
    public JsonElement? EmClaro { get; init; }

    public byte[]? Cifrado { get; init; }
}
