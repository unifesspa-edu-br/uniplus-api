namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConvidadosDasSalasTests
{
    private readonly IAgendaDasBancasRepository _agenda = Substitute.For<IAgendaDasBancasRepository>();
    private readonly IDesignacoesDeQuemAvaliaRepository _designacoes = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    private readonly IContatoDaPessoaNoProcessoRepository _contatos = Substitute.For<IContatoDaPessoaNoProcessoRepository>();
    private readonly ILeitorDasRespostasDasInscricoes _respostas = Substitute.For<ILeitorDasRespostasDasInscricoes>();
    private readonly IConfirmacaoDoEmailDaBancaRepository _confirmacoes = Substitute.For<IConfirmacaoDoEmailDaBancaRepository>();
    private readonly SessaoAConvidar _sessao = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UnixEpoch);

    [Fact]
    public async Task Ler_SemBancaEmExercicio_NaoConsultaContatos()
    {
        ConvidadosDaSessao resultado = await LerAsync();
        resultado.FaltaEmailNaBanca.Should().BeFalse();
        await _contatos.DidNotReceiveWithAnyArgs().ListarEmailsInstitucionaisAsync(default, default!, default);
    }

    [Fact]
    public async Task Ler_MesmaPessoaEmDuasDesignacoes_ContaUmaPessoa()
    {
        PessoaDaBanca pessoa = new("emissor", "conta");
        DesignacaoNaBanca titular = DesignacaoNaBanca.Criar(_sessao.BancaId, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, _sessao.IniciaEm);
        _designacoes.ListarEmExercicioAsync(default!, default, default).ReturnsForAnyArgs([titular, titular]);
        _contatos.ListarEmailsInstitucionaisAsync(default, default!, default).ReturnsForAnyArgs([Email.Criar("banca@example.org").Value!]);
        ConvidadosDaSessao resultado = await LerAsync();
        resultado.FaltaEmailNaBanca.Should().BeFalse();
        resultado.DaEntrevista.Should().Equal(resultado.DaDiscussao);
        resultado.DaDiscussao.Should().ContainSingle();
    }

    [Fact]
    public async Task Ler_IntegranteSemEmail_InformaAusencia()
    {
        DesignacaoNaBanca titular = DesignacaoNaBanca.Criar(_sessao.BancaId, new("emissor", "conta"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, _sessao.IniciaEm);
        _designacoes.ListarEmExercicioAsync(default!, default, default).ReturnsForAnyArgs([titular]);
        (await LerAsync()).FaltaEmailNaBanca.Should().BeTrue();
    }

    [Fact]
    public async Task Ler_DoisIntegrantesComMesmoEmail_ContaUmEndereco()
    {
        DesignacaoNaBanca primeira = DesignacaoNaBanca.Criar(_sessao.BancaId, new("emissor", "um"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, _sessao.IniciaEm);
        DesignacaoNaBanca segunda = DesignacaoNaBanca.Criar(_sessao.BancaId, new("emissor", "dois"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, _sessao.IniciaEm);
        _designacoes.ListarEmExercicioAsync(default!, default, default).ReturnsForAnyArgs([primeira, segunda]);
        _contatos.ListarEmailsInstitucionaisAsync(default, default!, default).ReturnsForAnyArgs(
            [Email.Criar("banca@example.org").Value!, Email.Criar("BANCA@example.org").Value!]);
        ConvidadosDaSessao resultado = await LerAsync();
        resultado.DaDiscussao.Should().ContainSingle();
        resultado.FaltaEmailNaBanca.Should().BeFalse();
    }

    [Fact]
    public async Task Ler_Sessao_ConsultaExercicioNoInicio()
    {
        await LerAsync();
        await _designacoes.Received(1).ListarEmExercicioAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_sessao.BancaId)), _sessao.IniciaEm, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Ler_DuasPessoasConfirmadas_IncluiAmbasSomenteNaEntrevista()
    {
        Guid primeira = Guid.NewGuid();
        Guid segunda = Guid.NewGuid();
        Guid inscricao = Guid.NewGuid();
        Guid outraInscricao = Guid.NewGuid();
        PessoaMarcadaNaSessao[] pessoas = [
            new PessoaMarcadaNaSessao(inscricao, primeira, new HashSet<Guid> { Guid.NewGuid() }),
            new PessoaMarcadaNaSessao(outraInscricao, segunda, new HashSet<Guid> { Guid.NewGuid() })];
        _agenda.ListarPessoasMarcadasAsync(default, default).ReturnsForAnyArgs(pessoas);
        _agenda.ListarEnviosDasConvocacoesAsync(default!, default).ReturnsForAnyArgs(pessoas);
        _respostas.LerDosEnviosAsync(default!, default!, default).ReturnsForAnyArgs(new Dictionary<Guid, RespostasLidas>
        { [primeira] = Resposta(inscricao, "candidata@gmail.com"), [segunda] = Resposta(outraInscricao, "outra@gmail.com") });
        _confirmacoes.ListarDasConvocacoesAsync(default!, default).ReturnsForAnyArgs(
            [Confirmacao(inscricao, primeira, true, true), Confirmacao(outraInscricao, segunda, true, false)]);
        ConvidadosDaSessao resultado = await LerAsync();
        resultado.DaEntrevista.Should().BeEquivalentTo("candidata@gmail.com", "outra@gmail.com");
        resultado.DaDiscussao.Should().BeEmpty();
    }

    [Fact]
    public async Task Ler_PessoaSemEnvio_NaoLeRespostas()
    {
        _agenda.ListarPessoasMarcadasAsync(default, default).ReturnsForAnyArgs([new PessoaMarcadaNaSessao(Guid.NewGuid(), Guid.NewGuid(), new HashSet<Guid>())]);
        (await LerAsync()).DaEntrevista.Should().BeEmpty();
        await _respostas.DidNotReceiveWithAnyArgs().LerDosEnviosAsync(default!, default!, default);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Ler_EnderecoDaPessoa_ExigeConfirmacaoDoMesmoEndereco(bool confirmado, bool mesmoEndereco)
    {
        Guid inscricao = Guid.NewGuid();
        Guid convocacao = Guid.NewGuid();
        PrepararResposta(inscricao, convocacao);
        _confirmacoes.ListarDasConvocacoesAsync(default!, default).ReturnsForAnyArgs(
            [Confirmacao(inscricao, convocacao, confirmado, mesmoEndereco)]);
        ConvidadosDaSessao resultado = await LerAsync();
        resultado.DaEntrevista.Contains("candidata@gmail.com", StringComparer.OrdinalIgnoreCase)
            .Should().Be(confirmado && mesmoEndereco);
        resultado.DaDiscussao.Should().BeEmpty();
    }

    private void PrepararResposta(Guid inscricao, Guid convocacao)
    {
        _agenda.ListarPessoasMarcadasAsync(default, default).ReturnsForAnyArgs(
            [new PessoaMarcadaNaSessao(inscricao, convocacao, new HashSet<Guid> { Guid.NewGuid() })]);
        _agenda.ListarEnviosDasConvocacoesAsync(default!, default).ReturnsForAnyArgs(
            [new PessoaMarcadaNaSessao(inscricao, convocacao, new HashSet<Guid> { Guid.NewGuid() })]);
        _respostas.LerDosEnviosAsync(default!, default!, default).ReturnsForAnyArgs(
            new Dictionary<Guid, RespostasLidas> { [convocacao] = Resposta(inscricao, "candidata@gmail.com") });
    }

    internal static RespostasLidas Resposta(Guid inscricao, string endereco)
    {
        Dictionary<string, JsonElement> dados = new(StringComparer.Ordinal)
        { [EnderecoDoGmail.CodigoDoDado] = JsonSerializer.SerializeToElement(endereco) };
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(Guid.NewGuid(),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), dados,
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio);
        return new(inscricao, 1, formulario);
    }

    internal static ConfirmacaoDoEmailDaBanca Confirmacao(Guid inscricao, Guid convocacao, bool confirmado, bool mesmoEndereco)
    {
        byte[] resumo = [1, 2, 3];
        ConfirmacaoDoEmailDaBanca pedido = ConfirmacaoDoEmailDaBanca.Pedir(Guid.NewGuid(),
            new(inscricao, convocacao, 1, mesmoEndereco ? "candidata@gmail.com" : "outra@gmail.com", Guid.NewGuid()),
            resumo, new(DateTimeOffset.UnixEpoch, TimeSpan.FromHours(1), 3));
        if (confirmado) pedido.Conferir(resumo, DateTimeOffset.UnixEpoch);
        return pedido;
    }

    [Fact]
    public void ToString_ComEnderecos_NaoMostraEnderecos()
    {
        ConvidadosDaSessao resultado = new(["banca@example.org"], ["banca@example.org"], false);
        resultado.ToString().Should().NotContain("banca@example.org");
    }

    [Fact]
    public void ToString_SemEnderecos_IdentificaORegistro()
    {
        ConvidadosDaSessao convidados = new([], [], false);
        convidados.ToString().Should().Be(nameof(ConvidadosDaSessao));
        _sessao.ToString().Should().NotContain("@");
        new PessoaMarcadaNaSessao(Guid.NewGuid(), Guid.NewGuid(), new HashSet<Guid>()).ToString().Should().NotContain("@");
    }

    private Task<ConvidadosDaSessao> LerAsync() =>
        new ConvidadosDasSalas(_agenda, _designacoes, _contatos, new(_agenda, _respostas, _confirmacoes)).LerAsync(_sessao, CancellationToken.None);
}
