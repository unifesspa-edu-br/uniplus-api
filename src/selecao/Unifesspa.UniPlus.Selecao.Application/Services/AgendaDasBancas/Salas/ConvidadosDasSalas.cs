namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne os endereços das salas; exclui candidatos não confirmados e candidatos da discussão.</summary>
public sealed class ConvidadosDasSalas(
    IAgendaDasBancasRepository agenda, IDesignacoesDeQuemAvaliaRepository designacoes,
    IContatoDaPessoaNoProcessoRepository contatos, GmailDasConvocacoes gmail)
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
        IReadOnlyDictionary<Guid, GmailDaConvocacao> lidos = await gmail.LerDosEnviosAsync(pessoas, ct).ConfigureAwait(false);
        foreach (GmailDaConvocacao endereco in lidos.Values.Where(static endereco => endereco.Confirmado)) entrevista.Add(endereco.Endereco);
    }
}

internal sealed record SessaoAConvidar(Guid SessaoId, Guid ProcessoSeletivoId, Guid BancaId, DateTimeOffset IniciaEm);

internal sealed record ConvidadosDaSessao(IReadOnlyCollection<string> DaEntrevista, IReadOnlyCollection<string> DaDiscussao, bool FaltaEmailNaBanca)
{
    public override string ToString() => nameof(ConvidadosDaSessao);
}
