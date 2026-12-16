namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Assinantes.CenarioDeAssinantes;

/// <summary>A lista e o detalhe só mostram o CPF mascarado; os contatos saem pela leitura registrada, depois da decisão de acesso.</summary>
public sealed class LeituraDosAssinantesTests
{
    private readonly CenarioDeAssinantes _cenario = new();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();

    [Fact(DisplayName = "A lista e o detalhe não carregam e-mail, telefone nem o CPF inteiro")]
    public async Task ListaEDetalhe_SoCpfMascarado()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        Permitir();
        _cenario.Repositorio.ListarDaUnidadeAsync(_cenario.UnidadeDeOrigem.Id, Arg.Any<CancellationToken>()).Returns([pessoa]);

        Result<IReadOnlyList<AssinanteDto>> lista = await ListarAsync();
        Result<AssinanteDto> detalhe = await ObterAsync(pessoa.Id);

        string json = JsonSerializer.Serialize(lista.Value) + JsonSerializer.Serialize(detalhe.Value);
        json.Should().Contain("***.982.247-**").And.NotContainAny(EmailDaPessoa, TelefoneDaPessoa, "94999990000", CpfDaPessoa);
    }

    [Fact(DisplayName = "A lista registra a leitura de cada pessoa antes de entregar o CPF mascarado")]
    public async Task Lista_RegistraCadaPessoa()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        Permitir();
        _cenario.Repositorio.ListarDaUnidadeAsync(_cenario.UnidadeDeOrigem.Id, Arg.Any<CancellationToken>()).Returns([pessoa]);

        await ListarAsync();

        await _verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Any<DecisaoPermitida>(), ResourceTiposConfiguracao.CadastroDeAssinantes,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == pessoa.Id), false, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O detalhe registra a leitura da pessoa antes de entregar o CPF mascarado")]
    public async Task Detalhe_RegistraAPessoa()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        Permitir();

        Result<AssinanteDto> detalhe = await ObterAsync(pessoa.Id);

        detalhe.IsSuccess.Should().BeTrue();
        await _verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Any<DecisaoPermitida>(), ResourceTiposConfiguracao.CadastroDeAssinantes,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == pessoa.Id), false, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A falha de gravação do registro recusa a lista e o detalhe, sem entregar o CPF mascarado")]
    public async Task FalhaDoRegistro_RecusaAResposta()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        Permitir();
        _cenario.Repositorio.ListarDaUnidadeAsync(_cenario.UnidadeDeOrigem.Id, Arg.Any<CancellationToken>()).Returns([pessoa]);
        _verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new RegistroDeAcessoNaoGravadoException()));

        await FluentActions.Awaiting(ListarAsync).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await FluentActions.Awaiting(() => ObterAsync(pessoa.Id)).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Fact(DisplayName = "Lista e detalhe sem permissão respondem «não existe», registram o desfecho e não leem o cadastro")]
    public async Task ListaEDetalhe_SemPermissao_NaoLeOCadastro()
    {
        _verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, PermissaoConfiguracao.AssinantesManter.Requisito));

        Result<IReadOnlyList<AssinanteDto>> lista = await ListarAsync();
        Result<AssinanteDto> detalhe = await ObterAsync(Guid.CreateVersion7());

        lista.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.NaoEncontrado);
        detalhe.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.NaoEncontrado);
        await _cenario.Repositorio.DidNotReceiveWithAnyArgs().ListarDaUnidadeAsync(default, default);
        await _cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterPorIdNaUnidadeAsync(default, default, default);
        await _verificador.Received(2).RegistrarDesfechoAsync(Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Detalhe de cadastro de outra unidade responde «não existe»")]
    public async Task Detalhe_OutraUnidade_NaoEncontrado()
    {
        Permitir();

        Result<AssinanteDto> detalhe = await ObterAsync(Guid.CreateVersion7());

        detalhe.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.NaoEncontrado);
    }

    [Fact(DisplayName = "Leitura de contatos sem permissão responde «não existe», registra o desfecho e não chama o repositório")]
    public async Task Contatos_PermissaoNegada_NaoLeOCadastro()
    {
        _verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, PermissaoConfiguracao.AssinantesManter.Requisito));

        Result<ContatosDoAssinanteDto> resposta = await LerAsync(Guid.CreateVersion7());

        resposta.Errors[0].Error.Code.Should().Be(CadastroDeAssinantesErrorCodes.NaoEncontrado);
        await _cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterPorIdNaUnidadeAsync(default, default, default);
        await _verificador.Received(1).RegistrarDesfechoAsync(Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Leitura de contatos sem identidade responde «não existe» sem chamar o repositório")]
    public async Task Contatos_SemIdentidade_NaoLeOCadastro()
    {
        _verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(SemSujeito.Instancia);

        Result<ContatosDoAssinanteDto> resposta = await LerAsync(Guid.CreateVersion7());

        resposta.IsFailure.Should().BeTrue();
        await _cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterPorIdNaUnidadeAsync(default, default, default);
    }

    [Fact(DisplayName = "Leitura de contatos permitida registra a leitura da pessoa e só então entrega e-mail e telefone")]
    public async Task Contatos_PermissaoConcedida_RegistraAAssociacaoEEntrega()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        _verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(
            DecisaoDeAcessoDeTeste.Permitida(PermissaoConfiguracao.AssinantesManter.Requisito));

        Result<ContatosDoAssinanteDto> resposta = await LerAsync(pessoa.Id);

        resposta.Value.Should().Be(new ContatosDoAssinanteDto(pessoa.Id, EmailDaPessoa, "94999990000"));
        await _verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Any<DecisaoPermitida>(), ResourceTiposConfiguracao.ContatosDeAssinante,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == pessoa.Id), false, Arg.Any<CancellationToken>());
    }

    private void Permitir() =>
        _verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(
            DecisaoDeAcessoDeTeste.Permitida(PermissaoConfiguracao.AssinantesManter.Requisito));

    private Task<Result<IReadOnlyList<AssinanteDto>>> ListarAsync() =>
        ListarAssinantesDaUnidadeQueryHandler.Handle(new(_cenario.UnidadeDeOrigem.Id), _cenario.Repositorio, _verificador, CancellationToken.None);

    private Task<Result<AssinanteDto>> ObterAsync(Guid id) =>
        ObterAssinanteQueryHandler.Handle(new(_cenario.UnidadeDeOrigem.Id, id), _cenario.Repositorio, _verificador, CancellationToken.None);

    private Task<Result<ContatosDoAssinanteDto>> LerAsync(Guid id) =>
        LerContatosDoAssinanteQueryHandler.Handle(new(_cenario.UnidadeDeOrigem.Id, id), _cenario.Repositorio, _verificador, CancellationToken.None);
}
