namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Grava no histórico o que um envio mudou nas respostas, nos endereços e nos aceites (ADR-0141): o valor novo do que entrou ou
/// mudou e a retirada do que saiu. O que ficou igual não gera registro. Tudo entra na transação de quem chama.
/// </summary>
public sealed class HistoricoDasRespostasNoEnvio(IHistoricoDaInscricaoRepository historicos, ValorGravadoDaResposta valores)
{
    internal async Task RegistrarAsync(AutoriaDoEnvio autoria, ValoresEnviados antes, ValoresEnviados depois, CancellationToken cancellationToken)
    {
        foreach (Mudanca mudanca in await MudancasAsync(antes, depois, cancellationToken).ConfigureAwait(false))
        {
            historicos.Adicionar(Registro(autoria, mudanca));
        }
    }

    private async Task<List<Mudanca>> MudancasAsync(ValoresEnviados antes, ValoresEnviados depois, CancellationToken cancellationToken)
    {
        List<Mudanca> mudancas = [];
        foreach ((ChaveDaRespostaNoHistorico chave, ValorEnviado novo) in depois.PorChave)
        {
            ValorEnviado? anterior = antes.PorChave.GetValueOrDefault(chave);
            if (anterior is null || !await MesmoValorAsync(chave.DadoCodigo, anterior, novo, cancellationToken).ConfigureAwait(false))
                mudancas.Add(new(chave, anterior, novo));
        }

        mudancas.AddRange(antes.PorChave.Where(a => !depois.PorChave.ContainsKey(a.Key)).Select(static a => new Mudanca(a.Key, a.Value, null)));
        return mudancas;
    }

    // A cifra do mesmo valor muda a cada vez que ele é cifrado: bytes diferentes só dizem que é preciso comparar em claro.
    private async Task<bool> MesmoValorAsync(string dadoCodigo, ValorEnviado anterior, ValorEnviado novo, CancellationToken cancellationToken)
    {
        if (anterior.Cifrado is { } cifraAnterior && novo.Cifrado is { } cifraNova && cifraAnterior.AsSpan().SequenceEqual(cifraNova)) return true;
        return JsonElement.DeepEquals(
            await EmClaroAsync(dadoCodigo, anterior, cancellationToken).ConfigureAwait(false),
            await EmClaroAsync(dadoCodigo, novo, cancellationToken).ConfigureAwait(false));
    }

    private async Task<JsonElement> EmClaroAsync(string dadoCodigo, ValorEnviado valor, CancellationToken cancellationToken) =>
        valor.EmClaro ?? await valores.DecifrarDoDadoAsync(dadoCodigo, valor.Cifrado!, cancellationToken).ConfigureAwait(false);

    private static HistoricoDaResposta Registro(AutoriaDoEnvio autoria, Mudanca mudanca) =>
        Registro(autoria, mudanca.Novo ?? mudanca.Anterior!) with
        {
            GrupoCodigo = mudanca.Chave.GrupoCodigo,
            MembroId = mudanca.Chave.MembroId,
            DadoCodigo = mudanca.Chave.DadoCodigo,
            Posicao = mudanca.Chave.Posicao,
            Operacao = mudanca.Novo is null ? OperacaoDoHistoricoDaResposta.Removido : OperacaoDoHistoricoDaResposta.Gravado,
            ValorJson = mudanca.Novo?.EmClaro?.GetRawText(),
            ValorCifrado = mudanca.Novo?.Cifrado,
        };

    private static HistoricoDaResposta Registro(AutoriaDoEnvio autoria, ValorEnviado referido) => new()
    {
        InscricaoId = autoria.InscricaoId,
        PreenchimentoId = referido.PreenchimentoId,
        OcorrenciaId = referido.OcorrenciaId,
        FaseChave = referido.FaseChave,
        Autoria = AutoriaDoHistorico.PessoaCandidata,
        Conta = autoria.Conta,
        RegistradoEm = autoria.Instante,
        Origem = referido.Origem,
        Tipo = referido.Tipo,
    };

    /// <summary>O valor de um dado antes e depois do envio: sem anterior, o dado entrou; sem novo, saiu.</summary>
    private sealed class Mudanca(ChaveDaRespostaNoHistorico chave, ValorEnviado? anterior, ValorEnviado? novo)
    {
        public ChaveDaRespostaNoHistorico Chave { get; } = chave;

        public ValorEnviado? Anterior { get; } = anterior;

        public ValorEnviado? Novo { get; } = novo;
    }
}
