namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;

using System.Text;

using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// A tradução entre a pessoa cadastrada para assinar e o registro gravado (ADR-0121, Opção C): cifra e decifra CPF,
/// e-mail e telefone com as chaves do módulo, de forma assíncrona e na fronteira do repositório.
/// </summary>
internal sealed class ConversaoDoCadastroDeAssinante
{
    private readonly IUniPlusEncryptionService _cifra;
    private readonly IUniPlusBlindIndexService _indiceCego;

    public ConversaoDoCadastroDeAssinante(IUniPlusEncryptionService cifra, IUniPlusBlindIndexService indiceCego)
    {
        ArgumentNullException.ThrowIfNull(cifra);
        ArgumentNullException.ThrowIfNull(indiceCego);
        _cifra = cifra;
        _indiceCego = indiceCego;
    }

    public Task<byte[]> IndiceCegoDoCpfAsync(Cpf cpf, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cpf);
        return CalculoDoIndiceCegoDoCpf.ComputarAsync(_indiceCego, ConfiguracaoEncryptionKeys.IdentificadoresHmac, cpf.Valor, cancellationToken);
    }

    public async Task<CadastroDeAssinanteRecord> NovoRegistroAsync(PessoaCadastradaParaAssinar pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        CadastroDeAssinanteRecord registro = new(pessoa.Id)
        {
            CpfCifrado = await CifrarAsync(ConfiguracaoEncryptionKeys.IdentificadoresAesGcm, pessoa.Cpf.Valor, cancellationToken).ConfigureAwait(false),
            CpfIndiceCego = await IndiceCegoDoCpfAsync(pessoa.Cpf, cancellationToken).ConfigureAwait(false),
            ReferenciaDoConvite = pessoa.ReferenciaDoConvite,
        };
        await AplicarAsync(registro, pessoa, cancellationToken).ConfigureAwait(false);
        return registro;
    }

    /// <summary>
    /// Grava no registro o estado da pessoa, menos o CPF e a referência do convite, que não mudam. Os contatos são
    /// cifrados antes de qualquer campo ser tocado: se a cifra falhar, o registro rastreado fica como estava.
    /// </summary>
    public async Task AplicarAsync(CadastroDeAssinanteRecord registro, PessoaCadastradaParaAssinar pessoa, CancellationToken cancellationToken)
    {
        byte[] email = await CifrarAsync(ConfiguracaoEncryptionKeys.ContatosAesGcm, pessoa.Email.Valor, cancellationToken).ConfigureAwait(false);
        byte[] telefone = await CifrarAsync(ConfiguracaoEncryptionKeys.ContatosAesGcm, pessoa.Telefone.Valor, cancellationToken).ConfigureAwait(false);
        registro.EmailCifrado = email;
        registro.TelefoneCifrado = telefone;
        AplicarCamposEmClaro(registro, pessoa);
    }

    public async Task<PessoaCadastradaParaAssinar> ParaDominioAsync(CadastroDeAssinanteRecord registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registro);
        string cpf = await DecifrarAsync(ConfiguracaoEncryptionKeys.IdentificadoresAesGcm, registro.CpfCifrado, cancellationToken).ConfigureAwait(false);
        string email = await DecifrarAsync(ConfiguracaoEncryptionKeys.ContatosAesGcm, registro.EmailCifrado, cancellationToken).ConfigureAwait(false);
        string telefone = await DecifrarAsync(ConfiguracaoEncryptionKeys.ContatosAesGcm, registro.TelefoneCifrado, cancellationToken).ConfigureAwait(false);
        return PessoaCadastradaParaAssinar.Reidratar(Gravada(registro, cpf, email, telefone));
    }

    private static void AplicarCamposEmClaro(CadastroDeAssinanteRecord registro, PessoaCadastradaParaAssinar pessoa)
    {
        registro.Nome = pessoa.Nome;
        registro.UnidadeId = pessoa.UnidadeId;
        registro.Situacao = (short)pessoa.Situacao;
        registro.RevisaoDoAceite = pessoa.Aceite.RevisaoAtual;
        registro.RevisaoConfirmada = pessoa.Aceite.RevisaoConfirmada;
        registro.PrimeiroAceiteEm = pessoa.Aceite.PrimeiroAceiteEm;
        registro.UltimoAceiteEm = pessoa.Aceite.UltimoAceiteEm;
        registro.ContaEmissor = pessoa.Aceite.ContaEmissor;
        registro.ContaCodigo = pessoa.Aceite.ContaCodigo;
        registro.AvisoDeAceiteId = pessoa.AvisoDeAceiteEmAberto;
        registro.VersaoDoCadastro = pessoa.VersaoDoCadastro;
    }

    private static PessoaCadastradaGravada Gravada(CadastroDeAssinanteRecord r, string cpf, string email, string telefone) =>
        new(
            r.Id,
            r.Nome,
            ObjetoDeValorGravado.Reidratar(Cpf.Criar(cpf), nameof(Cpf)),
            ObjetoDeValorGravado.Reidratar(Email.Criar(email), nameof(Email)),
            ObjetoDeValorGravado.Reidratar(Telefone.Criar(telefone), nameof(Telefone)),
            r.UnidadeId,
            (SituacaoDoCadastroDeAssinante)r.Situacao,
            r.ReferenciaDoConvite,
            AceiteDoPapelDeAssinante.Reidratar(r.RevisaoDoAceite, r.RevisaoConfirmada, r.PrimeiroAceiteEm, r.UltimoAceiteEm, r.ContaEmissor, r.ContaCodigo),
            r.VersaoDoCadastro,
            r.AvisoDeAceiteId,
            new CarimbosDaPessoaGravada(r.CreatedAt, r.UpdatedAt, r.CreatedBy, r.UpdatedBy, r.DeletedAt, r.DeletedBy));

    private Task<byte[]> CifrarAsync(string chave, string valor, CancellationToken cancellationToken) =>
        _cifra.EncryptAsync(chave, Encoding.UTF8.GetBytes(valor), cancellationToken);

    private async Task<string> DecifrarAsync(string chave, byte[] cifrado, CancellationToken cancellationToken) =>
        Encoding.UTF8.GetString(await _cifra.DecryptAsync(chave, cifrado, cancellationToken).ConfigureAwait(false));
}
