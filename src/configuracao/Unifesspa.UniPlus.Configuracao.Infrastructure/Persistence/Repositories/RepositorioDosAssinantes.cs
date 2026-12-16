namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// O cadastro de quem pode assinar, com CPF, e-mail e telefone cifrados na fronteira do repositório (ADR-0121, Opção C).
/// O agregado fica em claro no domínio; o registro guarda os bytes. A busca pelo CPF usa o índice cego.
/// </summary>
public sealed class RepositorioDosAssinantes : IRepositorioDosAssinantes
{
    private readonly UniPlusDbContext _dbContext;
    private readonly ConversaoDoCadastroDeAssinante _conversao;

    public RepositorioDosAssinantes(UniPlusDbContext dbContext, IUniPlusEncryptionService cifra, IUniPlusBlindIndexService indiceCego)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
        _conversao = new ConversaoDoCadastroDeAssinante(cifra, indiceCego);
    }

    public async Task<PessoaCadastradaParaAssinar?> ObterPorIdNaUnidadeAsync(Guid id, Guid unidadeId, CancellationToken cancellationToken)
    {
        CadastroDeAssinanteRecord? registro = await _dbContext.CadastroDeAssinantes
            .FirstOrDefaultAsync(r => r.Id == id && r.UnidadeId == unidadeId, cancellationToken)
            .ConfigureAwait(false);
        return await ParaDominioOuNuloAsync(registro, cancellationToken).ConfigureAwait(false);
    }

    public async Task<PessoaCadastradaParaAssinar?> ObterPorReferenciaDoConviteECpfAsync(
        Guid referenciaDoConvite, Cpf cpf, CancellationToken cancellationToken)
    {
        byte[] indice = await _conversao.IndiceCegoDoCpfAsync(cpf, cancellationToken).ConfigureAwait(false);
        CadastroDeAssinanteRecord? registro = await _dbContext.CadastroDeAssinantes
            .FirstOrDefaultAsync(r => r.ReferenciaDoConvite == referenciaDoConvite && r.CpfIndiceCego == indice, cancellationToken)
            .ConfigureAwait(false);
        return await ParaDominioOuNuloAsync(registro, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> ExisteCpfAsync(Cpf cpf, CancellationToken cancellationToken)
    {
        byte[] indice = await _conversao.IndiceCegoDoCpfAsync(cpf, cancellationToken).ConfigureAwait(false);
        return await _dbContext.CadastroDeAssinantes
            .AsNoTracking()
            .AnyAsync(r => r.CpfIndiceCego == indice, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task AdicionarAsync(PessoaCadastradaParaAssinar pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        CadastroDeAssinanteRecord registro = await _conversao.NovoRegistroAsync(pessoa, cancellationToken).ConfigureAwait(false);
        _dbContext.CadastroDeAssinantes.Add(registro);
    }

    public async Task AtualizarAsync(PessoaCadastradaParaAssinar pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        CadastroDeAssinanteRecord registro = RegistroRastreado(pessoa);
        await _conversao.AplicarAsync(registro, pessoa, cancellationToken).ConfigureAwait(false);
    }

    public void Remover(PessoaCadastradaParaAssinar pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        _dbContext.CadastroDeAssinantes.Remove(RegistroRastreado(pessoa));
    }

    public async Task<IReadOnlyList<PessoaCadastradaParaAssinar>> ListarDaUnidadeAsync(Guid unidadeId, CancellationToken cancellationToken)
    {
        List<CadastroDeAssinanteRecord> registros = await RegistrosDaUnidadeEmOrdem(unidadeId).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<PessoaCadastradaParaAssinar> pessoas = [];
        foreach (CadastroDeAssinanteRecord registro in registros)
        {
            pessoas.Add(await _conversao.ParaDominioAsync(registro, cancellationToken).ConfigureAwait(false));
        }

        return pessoas;
    }

    private IQueryable<CadastroDeAssinanteRecord> RegistrosDaUnidadeEmOrdem(Guid unidadeId) =>
        _dbContext.CadastroDeAssinantes.AsNoTracking().Where(r => r.UnidadeId == unidadeId).OrderBy(r => r.Nome).ThenBy(r => r.Id);

    // A pessoa só chega ao repositório para ser alterada depois de obtida por ele, que rastreou o registro.
    private CadastroDeAssinanteRecord RegistroRastreado(PessoaCadastradaParaAssinar pessoa) =>
        _dbContext.CadastroDeAssinantes.Local.FirstOrDefault(r => r.Id == pessoa.Id)
        ?? throw new InvalidOperationException("O cadastro precisa ter sido obtido pelo repositório antes de ser alterado ou removido.");

    private async Task<PessoaCadastradaParaAssinar?> ParaDominioOuNuloAsync(CadastroDeAssinanteRecord? registro, CancellationToken cancellationToken) =>
        registro is null ? null : await _conversao.ParaDominioAsync(registro, cancellationToken).ConfigureAwait(false);
}
