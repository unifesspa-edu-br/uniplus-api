namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê o endereço enviado e sua confirmação nas convocações informadas.</summary>
public sealed class GmailDasConvocacoes(IAgendaDasBancasRepository agenda, ILeitorDasRespostasDasInscricoes respostas,
    IConfirmacaoDoEmailDaBancaRepository confirmacoes)
{
    internal async Task<IReadOnlyDictionary<Guid, GmailDaConvocacao>> LerAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return new Dictionary<Guid, GmailDaConvocacao>();
        return await LerDosEnviosAsync(await agenda.ListarEnviosDasConvocacoesAsync(ids, ct).ConfigureAwait(false), ct).ConfigureAwait(false);
    }

    /// <summary>A mesma leitura, para quem já tem os envios das convocações.</summary>
    internal async Task<IReadOnlyDictionary<Guid, GmailDaConvocacao>> LerDosEnviosAsync(IReadOnlyCollection<PessoaMarcadaNaSessao> pessoas, CancellationToken ct)
    {
        RespostasDeEnvios[] envios = [.. pessoas.Where(static p => p.EnviosDaConvocacao.Count > 0).Select(static p => new RespostasDeEnvios(p.ConvocacaoId, p.InscricaoId, p.EnviosDaConvocacao))];
        if (envios.Length == 0) return new Dictionary<Guid, GmailDaConvocacao>();
        RespostasPedidas pedidas = new(new HashSet<string>(StringComparer.Ordinal) { EnderecoDoGmail.CodigoDoDado },
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal));
        IReadOnlyDictionary<Guid, RespostasLidas> lidas = await respostas.LerDosEnviosAsync(envios, pedidas, ct).ConfigureAwait(false);
        IReadOnlyList<ConfirmacaoDoEmailDaBanca> pedidos = await confirmacoes.ListarDasConvocacoesAsync([.. envios.Select(static e => e.Chave)], ct).ConfigureAwait(false);
        return Montar(lidas, pedidos);
    }

    private static Dictionary<Guid, GmailDaConvocacao> Montar(
        IReadOnlyDictionary<Guid, RespostasLidas> lidas, IReadOnlyList<ConfirmacaoDoEmailDaBanca> pedidos)
    {
        Dictionary<Guid, GmailDaConvocacao> resultado = [];
        ILookup<Guid, ConfirmacaoDoEmailDaBanca> porConvocacao = pedidos.ToLookup(static p => p.ConvocacaoId);
        foreach ((Guid id, RespostasLidas lida) in lidas)
            if (Endereco(lida) is { } endereco)
                resultado[id] = new(endereco.Valor, new CodigosDoEmailDaConvocacao(porConvocacao[id]).EstaConfirmado(endereco.Valor));
        return resultado;
    }

    private static Email? Endereco(RespostasLidas lida) =>
        lida.Formulario.Preenchimento.Respostas.TryGetValue(EnderecoDoGmail.CodigoDoDado, out JsonElement valor) &&
        valor.ValueKind == JsonValueKind.String ? EnderecoDoGmail.Ler(valor.GetString()) : null;
}

internal sealed record GmailDaConvocacao(string Endereco, bool Confirmado)
{
    public override string ToString() => nameof(GmailDaConvocacao);
}
