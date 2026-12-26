namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class InscricaoDoDonoTests
{
    private readonly IConsultasDaInscricaoDoDono _inscricoes = Substitute.For<IConsultasDaInscricaoDoDono>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly Guid _processoId = Guid.CreateVersion7();

    [Theory]
    [InlineData(null, "O token não traz o claim cpf — só um candidato autenticado com CPF pode salvar a inscrição.")]
    [InlineData("inválido", "O claim cpf do token não é um CPF válido.")]
    public async Task InscricaoAtivaDoCandidato_CpfAusenteOuInvalido_RecusaSemConsultar(string? cpf, string mensagem)
    {
        _usuario.Cpf.Returns(cpf);
        InscricaoAtivaDoCandidato acesso = new(new InscricaoDoDono(_inscricoes, _usuario));
        Result<Inscricao> resultado = await acesso.ObterAsync(_processoId, _usuario, "salvar a inscrição", CancellationToken.None);
        resultado.Error!.Code.Should().Be("Inscricao.CpfAusenteNoToken");
        resultado.Error.Message.Should().Be(mensagem);
        _inscricoes.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("inválido")]
    public async Task ObterAtivaAsync_CpfAusenteOuInvalido_RecusaSemConsultar(string? cpf)
    {
        _usuario.Cpf.Returns(cpf);
        Result<Inscricao> resultado = await ObterAsync();
        resultado.Error!.Code.Should().Be("Inscricao.CpfAusenteNoToken");
        _inscricoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task ObterAtivaAsync_SemInscricaoESemSub_RecusaSemLerConteudo()
    {
        _usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        Result<Inscricao> resultado = await ObterAsync();
        resultado.Error!.Code.Should().Be("Inscricao.NaoEncontrada");
        await NaoLeuConteudoAsync();
    }

    [Theory]
    [InlineData("outra-conta", "Inscricao.DonoDivergente")]
    [InlineData("", "Inscricao.ContaIdObrigatorio")]
    [InlineData(null, "Inscricao.ContaIdObrigatorio")]
    public async Task ObterAtivaAsync_ContaInvalida_RecusaSemLerConteudo(string? conta, string erro)
    {
        PrepararInscricao(conta);
        Result<Inscricao> resultado = await ObterAsync();
        resultado.Error!.Code.Should().Be(erro);
        await NaoLeuConteudoAsync();
        _inscricoes.ReceivedCalls().Should().ContainSingle();
    }

    [Fact]
    public async Task ObterAtivaAsync_Dono_DevolveInscricao()
    {
        Inscricao inscricao = PrepararInscricao("conta-original");
        Result<Inscricao> resultado = await ObterAsync();
        resultado.Value.Should().BeSameAs(inscricao);
        await _inscricoes.Received(1).ObterPorIdECpfEContaAsync(inscricao.Id, inscricao.Titular.Cpf, "conta-original", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("outra-conta", "Inscricao.DonoDivergente")]
    [InlineData(null, "Inscricao.ContaIdObrigatorio")]
    public async Task ObterUltimaAsync_ContaInvalida_RecusaSemLerConteudo(string? conta, string erro)
    {
        Inscricao inscricao = PrepararUltima(conta);
        Result<Inscricao> resultado = await ObterUltimaAsync(inscricao.Titular.Cpf);
        resultado.Error!.Code.Should().Be(erro);
        await NaoLeuConteudoAsync();
    }

    [Fact]
    public async Task ObterIdDaAtivaAsync_Dono_DevolveOIdentificadorSemLerConteudo()
    {
        Inscricao inscricao = PrepararInscricao("conta-original");

        (await ObterIdAsync()).Value.Should().Be(inscricao.Id);

        await NaoLeuConteudoAsync();
    }

    [Theory]
    [InlineData("outra-conta", "Inscricao.DonoDivergente")]
    [InlineData(null, "Inscricao.ContaIdObrigatorio")]
    public async Task ObterIdDaAtivaAsync_ContaInvalida_Recusa(string? conta, string erro)
    {
        PrepararInscricao(conta);

        (await ObterIdAsync()).Error!.Code.Should().Be(erro);
    }

    [Theory]
    [InlineData(true, "Inscricao.NaoEncontrada")]
    [InlineData(false, "Inscricao.CpfAusenteNoToken")]
    public async Task ObterIdDaAtivaAsync_SemInscricaoOuSemCpf_Recusa(bool comCpf, string erro)
    {
        _usuario.Cpf.Returns(comCpf ? PersonasDeTeste.FernandaDrumond.Valor : null);

        (await ObterIdAsync()).Error!.Code.Should().Be(erro);
    }

    [Fact]
    public async Task ObterUltimaAsync_SemInscricao_RecusaSemLerConteudo()
    {
        Result<Inscricao> resultado = await ObterUltimaAsync(PersonasDeTeste.FernandaDrumond);
        resultado.Error!.Code.Should().Be("Inscricao.NaoEncontrada");
        await NaoLeuConteudoAsync();
    }

    [Fact]
    public async Task ObterUltimaAsync_Dono_DevolveInscricao()
    {
        Inscricao inscricao = PrepararUltima("conta-original");
        Result<Inscricao> resultado = await ObterUltimaAsync(inscricao.Titular.Cpf);
        resultado.Value.Should().BeSameAs(inscricao);
    }

    [Fact]
    public async Task ObterAtivaDoCpfAsync_ContaDivergente_RecusaAntesDaLeitura()
    {
        Inscricao inscricao = PrepararInscricao("outra-conta");
        Result<Inscricao> resultado = await new InscricaoDoDono(_inscricoes, _usuario)
            .ObterAtivaDoCpfAsync(_processoId, inscricao.Titular.Cpf, CancellationToken.None);
        resultado.Error!.Code.Should().Be("Inscricao.DonoDivergente");
        await NaoLeuConteudoAsync();
    }

    [Fact]
    public async Task ObterAtivaDoCpfAsync_InscricaoDesapareceu_DevolveNaoEncontrada()
    {
        Inscricao inscricao = PrepararInscricao("conta-original");
        _inscricoes.ObterPorIdECpfEContaAsync(inscricao.Id, inscricao.Titular.Cpf, "conta-original", Arg.Any<CancellationToken>())
            .Returns((Inscricao?)null);
        Result<Inscricao> resultado = await new InscricaoDoDono(_inscricoes, _usuario)
            .ObterAtivaDoCpfAsync(_processoId, inscricao.Titular.Cpf, CancellationToken.None);
        resultado.Error.Should().Be(Inscricao.NaoEncontrada);
    }

    [Theory]
    [InlineData("outra-conta", "Inscricao.DonoDivergente")]
    [InlineData(null, "Inscricao.ContaIdObrigatorio")]
    public async Task ConferirContasDoProcessoAsync_ContaInvalida_Recusa(string? conta, string codigo)
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        _usuario.UserId.Returns(conta);
        _inscricoes.ObterContasPorProcessoECpfAsync(_processoId, cpf, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<string>)["conta-original"]);
        DomainError? erro = await new InscricaoDoDono(_inscricoes, _usuario).ConferirContasDoProcessoAsync(_processoId, cpf, CancellationToken.None);
        erro!.Code.Should().Be(codigo);
        await NaoLeuConteudoAsync();
    }

    [Fact]
    public async Task ConferirContasDoProcessoAsync_ContasDoToken_NaoRecusa()
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        _usuario.UserId.Returns("conta-original");
        _inscricoes.ObterContasPorProcessoECpfAsync(_processoId, cpf, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<string>)["conta-original"]);
        DomainError? erro = await new InscricaoDoDono(_inscricoes, _usuario).ConferirContasDoProcessoAsync(_processoId, cpf, CancellationToken.None);
        erro.Should().BeNull();
    }

    private Inscricao PrepararUltima(string? conta)
    {
        Inscricao inscricao = PrepararInscricao(conta);
        _inscricoes.ObterDonoDaUltimaPorProcessoECpfAsync(_processoId, inscricao.Titular.Cpf, Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(inscricao.Id, inscricao.Titular.ContaId));
        return inscricao;
    }

    private Task<Result<Inscricao>> ObterUltimaAsync(Cpf cpf) =>
        new InscricaoDoDono(_inscricoes, _usuario).ObterUltimaAsync(_processoId, cpf, CancellationToken.None);

    [Fact]
    public async Task ObterAtivaTravadaAsync_OutraInscricaoAtivaDepoisDaTrava_NaoEntregaAQueNaoFoiTravada()
    {
        Inscricao inscricao = PrepararInscricao("conta-original");
        Guid travada = Guid.CreateVersion7();
        ITravaDaInscricao trava = Substitute.For<ITravaDaInscricao>();
        _inscricoes.ObterDonoDaAtivaPorProcessoECpfAsync(_processoId, inscricao.Titular.Cpf, Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(travada, "conta-original"), new DonoDaInscricao(inscricao.Id, "conta-original"));

        Result<Inscricao> resultado = await new InscricaoDoDono(_inscricoes, _usuario)
            .ObterAtivaTravadaAsync(_processoId, "recorrer", trava, CancellationToken.None);

        resultado.Error!.Code.Should().Be("Inscricao.NaoEncontrada");
        await trava.Received(1).TravarAsync(travada, Arg.Any<CancellationToken>());
    }

    private Task<Result<Guid>> ObterIdAsync() =>
        new InscricaoDoDono(_inscricoes, _usuario).ObterIdDaAtivaAsync(_processoId, "consultar as próprias sessões", CancellationToken.None);

    private Inscricao PrepararInscricao(string? conta)
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        Inscricao inscricao = Inscricao.Iniciar(_processoId, cpf, "conta-original", "https://issuer", Guid.CreateVersion7(), RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;
        _usuario.Cpf.Returns(cpf.Valor);
        _usuario.UserId.Returns(conta);
        _inscricoes.ObterDonoDaAtivaPorProcessoECpfAsync(_processoId, cpf, Arg.Any<CancellationToken>()).Returns(new DonoDaInscricao(inscricao.Id, "conta-original"));
        _inscricoes.ObterPorIdECpfEContaAsync(inscricao.Id, cpf, "conta-original", Arg.Any<CancellationToken>()).Returns(inscricao);
        return inscricao;
    }

    private Task<Result<Inscricao>> ObterAsync() => new InscricaoDoDono(_inscricoes, _usuario).ObterAtivaAsync(_processoId, "enviar a inscrição", CancellationToken.None);

    private async Task NaoLeuConteudoAsync() => await _inscricoes.DidNotReceiveWithAnyArgs().ObterPorIdECpfEContaAsync(default, default!, default!, default);
}
