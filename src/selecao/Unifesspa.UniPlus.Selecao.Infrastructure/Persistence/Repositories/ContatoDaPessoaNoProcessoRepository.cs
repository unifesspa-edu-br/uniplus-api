namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class ContatoDaPessoaNoProcessoRepository(UniPlusDbContext contexto, IUniPlusEncryptionService cifra)
    : IContatoDaPessoaNoProcessoRepository
{
    private DbSet<ContatoParaPortariaRecord> Contatos => contexto.Set<ContatoParaPortariaRecord>();

    public async Task<IReadOnlyList<Email>> ListarEmailsInstitucionaisAsync(
        Guid processoSeletivoId, IReadOnlyCollection<PessoaDaBanca> pessoas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoas);
        string[] contas = [.. pessoas.Select(static p => p.ContaId)];
        var gravados = await Contatos.AsNoTracking().Where(c => c.ProcessoSeletivoId == processoSeletivoId &&
            contas.Contains(c.ContaId) && c.EmailInstitucionalCifrado != null)
            .Select(c => new { c.Emissor, c.ContaId, c.EmailInstitucionalCifrado }).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<Email> emails = [];
        foreach (var gravado in gravados.Where(g => pessoas.Any(p => p.Emissor == g.Emissor && p.ContaId == g.ContaId)))
            emails.Add(Email.Criar(await DecifrarAsync(gravado.EmailInstitucionalCifrado!, cancellationToken).ConfigureAwait(false)).Value!);
        return emails;
    }

    public Task<bool> ExisteAsync(Guid processoSeletivoId, PessoaDaBanca pessoa, CancellationToken cancellationToken) =>
        Contatos.AnyAsync(c => c.ProcessoSeletivoId == processoSeletivoId && c.Emissor == pessoa.Emissor && c.ContaId == pessoa.ContaId, cancellationToken);

    public async Task<IReadOnlyList<ContatoDaPessoaNoProcesso>> ListarAsync(
        Guid processoSeletivoId, IReadOnlyCollection<PessoaDaBanca> pessoas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoas);
        string[] contas = [.. pessoas.Select(p => p.ContaId)];
        List<ContatoParaPortariaRecord> gravados = await ConsultarContatosAsync(processoSeletivoId, contas, cancellationToken).ConfigureAwait(false);
        List<ContatoDaPessoaNoProcesso> lidos = [];
        foreach (ContatoParaPortariaRecord gravado in gravados.Where(g => pessoas.Any(p => p.Emissor == g.Emissor && p.ContaId == g.ContaId)))
        {
            lidos.Add(await LerAsync(gravado, cancellationToken).ConfigureAwait(false));
        }

        return lidos;
    }

    private Task<List<ContatoParaPortariaRecord>> ConsultarContatosAsync(Guid processoSeletivoId, string[] contas, CancellationToken cancellationToken) =>
        Contatos.AsNoTracking()
            .Where(c => c.ProcessoSeletivoId == processoSeletivoId && contas.Contains(c.ContaId))
            .Select(c => new ContatoParaPortariaRecord
            {
                Id = c.Id,
                ProcessoSeletivoId = c.ProcessoSeletivoId,
                Emissor = c.Emissor,
                ContaId = c.ContaId,
                TelefoneCifrado = c.TelefoneCifrado,
                EmailCifrado = c.EmailCifrado,
            })
            .ToListAsync(cancellationToken);

    // A linha pode ainda não existir: a trava é pela conta no processo, e não pela linha.
    public Task TravarAsync(Guid processoSeletivoId, PessoaDaBanca pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return contexto.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended('selecao.contato_da_portaria:' || {processoSeletivoId.ToString()} || chr(10) || {pessoa.Emissor} || chr(10) || {pessoa.ContaId}, 0))",
            cancellationToken);
    }

    public async Task GravarAsync(ContatoDaPessoaNoProcesso contato, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contato);
        ContatoParaPortariaRecord gravado = await ObterAsync(contato.ProcessoSeletivoId, contato.Emissor, contato.ContaId, cancellationToken)
            .ConfigureAwait(false) ?? Novo(contato);
        gravado.TelefoneCifrado = await CifrarAsync(contato.Telefone.Valor, cancellationToken).ConfigureAwait(false);
        gravado.EmailCifrado = await CifrarAsync(contato.Email.Valor, cancellationToken).ConfigureAwait(false);
        if (contato.EmailInstitucional is { } institucional)
        {
            await GravarEmailInstitucionalAsync(gravado, institucional, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<bool> GravarEmailInstitucionalAsync(Guid processoSeletivoId, PessoaDaBanca pessoa, Email email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        ArgumentNullException.ThrowIfNull(email);
        ContatoParaPortariaRecord? gravado = await ObterAsync(processoSeletivoId, pessoa.Emissor, pessoa.ContaId, cancellationToken).ConfigureAwait(false);
        if (gravado is null)
        {
            return false;
        }

        await GravarEmailInstitucionalAsync(gravado, email, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task GravarEmailInstitucionalAsync(ContatoParaPortariaRecord gravado, Email email, CancellationToken cancellationToken) =>
        gravado.EmailInstitucionalCifrado = await CifrarAsync(email.Valor, cancellationToken).ConfigureAwait(false);

    public async Task RemoverAsync(Guid processoSeletivoId, PessoaDaBanca pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        if (await ObterAsync(processoSeletivoId, pessoa.Emissor, pessoa.ContaId, cancellationToken).ConfigureAwait(false) is { } gravado)
        {
            Contatos.Remove(gravado);
        }
    }

    private Task<ContatoParaPortariaRecord?> ObterAsync(Guid processoSeletivoId, string emissor, string contaId, CancellationToken cancellationToken) =>
        Contatos.FirstOrDefaultAsync(c => c.ProcessoSeletivoId == processoSeletivoId && c.Emissor == emissor && c.ContaId == contaId, cancellationToken);

    private ContatoParaPortariaRecord Novo(ContatoDaPessoaNoProcesso contato)
    {
        ContatoParaPortariaRecord novo = new()
        {
            Id = contato.Id,
            ProcessoSeletivoId = contato.ProcessoSeletivoId,
            Emissor = contato.Emissor,
            ContaId = contato.ContaId,
        };
        Contatos.Add(novo);
        return novo;
    }

    private async Task<ContatoDaPessoaNoProcesso> LerAsync(ContatoParaPortariaRecord gravado, CancellationToken cancellationToken)
    {
        string telefone = await DecifrarAsync(gravado.TelefoneCifrado, cancellationToken).ConfigureAwait(false);
        string email = await DecifrarAsync(gravado.EmailCifrado, cancellationToken).ConfigureAwait(false);
        Result<ContatoInformado> contato = ContatoInformado.Criar(telefone, email);
        return contato.IsSuccess
            ? ContatoDaPessoaNoProcesso.Reconstituir(
                gravado.Id, gravado.ProcessoSeletivoId, new PessoaDaBanca(gravado.Emissor, gravado.ContaId), contato.Value!)
            : throw new InvalidOperationException($"O contato {gravado.Id} gravado não é válido.");
    }

    private Task<byte[]> CifrarAsync(string valor, CancellationToken cancellationToken) =>
        cifra.EncryptAsync(SelecaoEncryptionKeys.ContatosAesGcm, Encoding.UTF8.GetBytes(valor), cancellationToken);

    private async Task<string> DecifrarAsync(byte[] cifrado, CancellationToken cancellationToken) =>
        Encoding.UTF8.GetString(await cifra.DecryptAsync(SelecaoEncryptionKeys.ContatosAesGcm, cifrado, cancellationToken).ConfigureAwait(false));
}
