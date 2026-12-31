namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne os endereços das salas; exclui candidatos não confirmados e candidatos da discussão.</summary>
public sealed class ConvidadosDasSalas(
    IAgendaDasBancasRepository agenda, IDesignacoesDeQuemAvaliaRepository designacoes,
    IContatoDaPessoaNoProcessoRepository contatos, ILeitorDasRespostasDasInscricoes respostas,
    IConfirmacaoDoEmailDaBancaRepository confirmacoes)
{
    internal async Task<ConvidadosDaSessao> LerAsync(SessaoAConvidar sessao, CancellationToken ct)
    {
        PessoaDaBanca[] pessoas = [.. (await designacoes.ListarEmExercicioAsync([sessao.BancaId], sessao.IniciaEm, ct)
            .ConfigureAwait(false)).Select(static d => d.Pessoa).DistinctBy(static p => (p.Emissor, p.ContaId))];
        IReadOnlyList<Email> emails = pessoas.Length == 0 ? [] : await contatos
            .ListarEmailsInstitucionaisAsync(sessao.ProcessoSeletivoId, pessoas, ct).ConfigureAwait(false);
        HashSet<string> banca = emails.Select(static e => e.Valor).ToHashSet(StringComparer.OrdinalIgnoreCase);
        HashSet<string> entrevista = new(banca, StringComparer.OrdinalIgnoreCase);
        await IncluirCandidatosAsync(sessao.SessaoId, entrevista, ct).ConfigureAwait(false);
        return new(entrevista, banca, emails.Count < pessoas.Length);
    }

    private async Task IncluirCandidatosAsync(Guid sessaoId, HashSet<string> entrevista, CancellationToken ct)
    {
        IReadOnlyList<PessoaMarcadaNaSessao> pessoas = await agenda.ListarPessoasMarcadasAsync(sessaoId, ct).ConfigureAwait(false);
        RespostasDeEnvios[] envios = [.. pessoas.Where(static p => p.EnviosDaConvocacao.Count > 0)
            .Select(static p => new RespostasDeEnvios(p.ConvocacaoId, p.InscricaoId, p.EnviosDaConvocacao))];
        if (envios.Length == 0) return;
        RespostasPedidas pedidas = new(new HashSet<string>(StringComparer.Ordinal) { EnderecoDoGmail.CodigoDoDado },
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal));
        IReadOnlyDictionary<Guid, RespostasLidas> lidas = await respostas.LerDosEnviosAsync(envios, pedidas, ct).ConfigureAwait(false);
        foreach (RespostasDeEnvios envio in envios.Where(envio => lidas.ContainsKey(envio.Chave)))
            if (Endereco(lidas[envio.Chave]) is { } endereco &&
                new CodigosDoEmailDaConvocacao(await confirmacoes.ListarDaConvocacaoAsync(envio.Chave, ct).ConfigureAwait(false))
                    .EstaConfirmado(endereco.Valor)) entrevista.Add(endereco.Valor);
    }

    private static Email? Endereco(RespostasLidas lida) =>
        lida.Formulario.Preenchimento.Respostas.TryGetValue(EnderecoDoGmail.CodigoDoDado, out JsonElement valor) &&
        valor.ValueKind == JsonValueKind.String ? EnderecoDoGmail.Ler(valor.GetString()) : null;
}

internal sealed record SessaoAConvidar(Guid SessaoId, Guid ProcessoSeletivoId, Guid BancaId, DateTimeOffset IniciaEm);

internal sealed record ConvidadosDaSessao(IReadOnlyCollection<string> DaEntrevista, IReadOnlyCollection<string> DaDiscussao, bool FaltaEmailNaBanca)
{
    public override string ToString() => nameof(ConvidadosDaSessao);
}
