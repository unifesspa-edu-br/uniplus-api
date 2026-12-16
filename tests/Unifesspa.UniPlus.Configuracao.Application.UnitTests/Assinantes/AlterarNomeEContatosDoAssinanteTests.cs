namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes.CenarioDeAssinantes;

/// <summary>A alteração parcial de nome e contatos: campo omitido conserva, aviso refeito só ao trocar o e-mail de quem não confirmou.</summary>
public sealed class AlterarNomeEContatosDoAssinanteTests
{
    private const string NovoEmail = "fulana.nova@exemplo.test";

    private readonly CenarioDeAssinantes _cenario = new();

    [Fact(DisplayName = "Campo omitido conserva o valor e só o informado muda")]
    public async Task Handle_SoNome_ConservaOsContatos()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await AlterarAsync(pessoa, nome: "Fulana Silva", email: null, telefone: null);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        pessoa.Nome.Should().Be("Fulana Silva");
        pessoa.Email.Valor.Should().Be(EmailDaPessoa);
        pessoa.Telefone.Valor.Should().Be("94999990000");
        mensagens.Should().BeEmpty();
    }

    [Fact(DisplayName = "Trocar o e-mail de quem não confirmou cancela o aviso anterior e envia ao endereço novo")]
    public async Task Handle_EmailNovoComAceitePendente_RefazOAviso()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        Guid? avisoEmAberto = pessoa.AvisoDeAceiteEmAberto;
        avisoEmAberto.Should().NotBeNull();
        Guid anterior = avisoEmAberto.Value;

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await AlterarAsync(pessoa, nome: null, email: NovoEmail, telefone: null);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        _cenario.Registro.Cancelados.Should().Equal(anterior);
        _cenario.Registro.Emails.Should().ContainSingle().Which.Destinatario.Should().Be(NovoEmail);
        mensagens.Should().ContainSingle();
        await _cenario.Repositorio.Received(1).AtualizarAsync(pessoa, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Trocar o e-mail de quem já tem o aceite vigente não envia aviso")]
    public async Task Handle_EmailNovoComAceiteVigente_NaoAvisa()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente(comAceiteConfirmado: true);

        (Result<AssinanteDto> resposta, IEnumerable<object> mensagens) = await AlterarAsync(pessoa, nome: null, email: NovoEmail, telefone: null);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        mensagens.Should().BeEmpty();
        _cenario.Registro.Cancelados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Valores informados inválidos somam as recusas na ordem nome, e-mail e telefone e não alteram o cadastro")]
    public async Task Handle_TudoInvalido_SomaAsRecusas()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();

        (Result<AssinanteDto> resposta, _) = await AlterarAsync(pessoa, nome: " ", email: "sem-arroba", telefone: "1");

        resposta.Errors.Select(erro => erro.Field).Should().Equal("nome", "email", "telefone");
        pessoa.Nome.Should().Be(NomeDaPessoa);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await _cenario.Repositorio.DidNotReceive().AtualizarAsync(Arg.Any<PessoaCadastradaParaAssinar>(), Arg.Any<CancellationToken>());
    }

    private Task<(Result<AssinanteDto> Resposta, IEnumerable<object> Mensagens)> AlterarAsync(
        PessoaCadastradaParaAssinar pessoa, string? nome, string? email, string? telefone) =>
        AlterarNomeEContatosDoAssinanteCommandHandler.Handle(
            new(_cenario.UnidadeDeOrigem.Id, pessoa.Id, pessoa.VersaoDoCadastro, nome, email, telefone),
            _cenario.Repositorio, _cenario.Convite, _cenario.UnitOfWork, CancellationToken.None);
}
