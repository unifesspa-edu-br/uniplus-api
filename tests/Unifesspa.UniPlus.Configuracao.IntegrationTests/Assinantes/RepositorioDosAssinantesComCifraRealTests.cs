namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O repositório de produção contra Postgres real e cifra real (ADR-0121): cadastra, lê pelo índice cego, altera pelo
/// agregado e confere que a linha guardada não traz CPF, e-mail nem telefone em claro.
/// </summary>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class RepositorioDosAssinantesComCifraRealTests : IAsyncLifetime
{
    private const string NovoEmail = "outro.endereco@exemplo.test";

    private readonly ConfiguracaoDbFixture _fixture;
    private readonly BancoDeAssinantes _banco;

    public RepositorioDosAssinantesComCifraRealTests(ConfiguracaoDbFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _fixture = fixture;
        _banco = new BancoDeAssinantes(fixture);
    }

    public Task InitializeAsync() => _banco.LimparAsync();

    public Task DisposeAsync() => _banco.LimparAsync();

    [Fact(DisplayName = "O cadastro grava CPF, e-mail e telefone cifrados e a leitura pelo índice cego devolve a pessoa com os dados em claro")]
    public async Task Cadastrar_GravaCifrado_ELePeloIndiceCego()
    {
        AssinanteDto cadastrada = await _banco.CadastrarAsync();
        PessoaCadastradaParaAssinar existente = await _banco.LerAsync(cadastrada.Id);

        PessoaCadastradaParaAssinar? pelaReferencia = await LerPelaReferenciaAsync(existente.ReferenciaDoConvite, BancoDeAssinantes.CpfDeTeste);

        pelaReferencia.Should().NotBeNull();
        pelaReferencia.Id.Should().Be(cadastrada.Id);
        pelaReferencia.Email.Valor.Should().Be(BancoDeAssinantes.EmailDeTeste);
        pelaReferencia.Telefone.Valor.Should().Be(BancoDeAssinantes.TelefoneNormalizado);
        (await ConferirSemTextoEmClaroAsync(cadastrada.Id, BancoDeAssinantes.CpfDeTeste, BancoDeAssinantes.EmailDeTeste, BancoDeAssinantes.TelefoneDeTeste)).Should().BeTrue();
    }

    [Fact(DisplayName = "Outro CPF com a mesma referência do convite não encontra o cadastro")]
    public async Task IndiceCego_OutroCpf_NaoEncontra()
    {
        AssinanteDto cadastrada = await _banco.CadastrarAsync();
        PessoaCadastradaParaAssinar existente = await _banco.LerAsync(cadastrada.Id);

        PessoaCadastradaParaAssinar? outroCpf = await LerPelaReferenciaAsync(existente.ReferenciaDoConvite, "11144477735");

        outroCpf.Should().BeNull();
    }

    [Fact(DisplayName = "O CPF cadastrado é reconhecido como existente pelo índice cego")]
    public async Task ExisteCpf_CpfCadastrado_Existe()
    {
        await _banco.CadastrarAsync();
        await using UniPlusDbContext contexto = _fixture.CreateDbContext(userId: null);

        bool existe = await _banco.Repositorio(contexto).ExisteCpfAsync(CpfValido(BancoDeAssinantes.CpfDeTeste), CancellationToken.None);
        bool outro = await _banco.Repositorio(contexto).ExisteCpfAsync(CpfValido("11144477735"), CancellationToken.None);

        existe.Should().BeTrue();
        outro.Should().BeFalse();
    }

    [Fact(DisplayName = "Alterar o e-mail pelo agregado regrava a coluna cifrada, e a leitura seguinte traz o novo valor sem texto em claro")]
    public async Task Alterar_RegravaCifrado()
    {
        AssinanteDto cadastrada = await _banco.CadastrarAsync();
        byte[] emailAntes = (await _banco.ColunasCifradasAsync(cadastrada.Id))[2];

        await AlterarEmailAsync(cadastrada.Id);

        PessoaCadastradaParaAssinar lida = await _banco.LerAsync(cadastrada.Id);
        lida.Email.Valor.Should().Be(NovoEmail);
        lida.Telefone.Valor.Should().Be(BancoDeAssinantes.TelefoneNormalizado);
        (await _banco.ColunasCifradasAsync(cadastrada.Id))[2].Should().NotEqual(emailAntes);
        (await ConferirSemTextoEmClaroAsync(cadastrada.Id, BancoDeAssinantes.CpfDeTeste, NovoEmail, BancoDeAssinantes.EmailDeTeste, BancoDeAssinantes.TelefoneDeTeste)).Should().BeTrue();
    }

    private Task<DesfechoDaOperacao> AlterarEmailAsync(Guid id) =>
        _banco.ExecutarAsync(async (repositorio, _, contexto) =>
        {
            PessoaCadastradaParaAssinar pessoa = await repositorio.ObterPorIdNaUnidadeAsync(id, _banco.Origem.Id, CancellationToken.None)
                ?? throw new InvalidOperationException("Cadastro de teste não encontrado.");
            pessoa.AlterarNomeOuContatos(null, Email.Criar(NovoEmail).Value ?? throw new InvalidOperationException("E-mail de teste inválido."), null).IsSuccess.Should().BeTrue();
            await repositorio.AtualizarAsync(pessoa, CancellationToken.None);
            await contexto.SalvarAlteracoesAsync();
            return true;
        });

    private static Cpf CpfValido(string cpf) =>
        Cpf.Criar(cpf).Value ?? throw new InvalidOperationException("CPF de teste inválido.");

    private async Task<PessoaCadastradaParaAssinar?> LerPelaReferenciaAsync(Guid referencia, string cpf)
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext(userId: null);
        return await _banco.Repositorio(contexto).ObterPorReferenciaDoConviteECpfAsync(referencia, CpfValido(cpf), CancellationToken.None);
    }

    private async Task<bool> ConferirSemTextoEmClaroAsync(Guid id, params string[] valores)
    {
        byte[][] colunas = await _banco.ColunasCifradasAsync(id);
        byte[][] procurados = [.. valores.Select(valor => Encoding.UTF8.GetBytes(valor)), .. valores.Select(valor => Encoding.UTF8.GetBytes(new string([.. valor.Where(char.IsDigit)])))];
        return colunas.All(coluna => procurados.All(procurado => procurado.Length == 0 || coluna.AsSpan().IndexOf(procurado) < 0));
    }
}
