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
        _cenario.Repositorio.ListarDaUnidadeAsync(_cenario.UnidadeDeOrigem.Id, Arg.Any<CancellationToken>()).Returns([pessoa]);

        Result<IReadOnlyList<AssinanteDto>> lista = await ListarAssinantesDaUnidadeQueryHandler.Handle(
            new(_cenario.UnidadeDeOrigem.Id), _cenario.Repositorio, CancellationToken.None);
        Result<AssinanteDto> detalhe = await ObterAssinanteQueryHandler.Handle(
            new(_cenario.UnidadeDeOrigem.Id, pessoa.Id), _cenario.Repositorio, CancellationToken.None);

        string json = JsonSerializer.Serialize(lista.Value) + JsonSerializer.Serialize(detalhe.Value);
        json.Should().Contain("***.982.247-**").And.NotContainAny(EmailDaPessoa, TelefoneDaPessoa, "94999990000", CpfDaPessoa);
    }

    [Fact(DisplayName = "Detalhe de cadastro de outra unidade responde «não existe»")]
    public async Task Detalhe_OutraUnidade_NaoEncontrado()
    {
        Result<AssinanteDto> detalhe = await ObterAssinanteQueryHandler.Handle(
            new(_cenario.UnidadeDeOrigem.Id, Guid.CreateVersion7()), _cenario.Repositorio, CancellationToken.None);

        detalhe.Error!.Code.Should().Be(CadastroDeAssinantesErrorCodes.NaoEncontrado);
    }

    [Fact(DisplayName = "Leitura de contatos sem permissão responde «não existe», registra o desfecho e não chama o repositório")]
    public async Task Contatos_PermissaoNegada_NaoLeOCadastro()
    {
        _verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, PermissaoConfiguracao.AssinantesManter.Requisito));

        Result<ContatosDoAssinanteDto> resposta = await LerAsync(Guid.CreateVersion7());

        resposta.Error!.Code.Should().Be(CadastroDeAssinantesErrorCodes.NaoEncontrado);
        await _cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterPorIdNaUnidadeAsync(default, default, default);
        await _verificador.Received(1).RegistrarDesfechoAsync(Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Leitura de contatos sem identidade responde «não existe» sem chamar o repositório")]
    public async Task Contatos_SemIdentidade_NaoLeOCadastro()
    {
        _verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(SemSujeito.Instancia);

        Result<ContatosDoAssinanteDto> resposta = await LerAsync(Guid.CreateVersion7());

        resposta.IsFailure.Should().BeTrue();
        await _cenario.Repositorio.DidNotReceiveWithAnyArgs().ObterPorIdNaUnidadeAsync(default, default, default);
    }

    [Fact(DisplayName = "Leitura de contatos permitida registra a leitura da pessoa e só então entrega e-mail e telefone")]
    public async Task Contatos_PermissaoConcedida_RegistraAAssociacaoEEntrega()
    {
        PessoaCadastradaParaAssinar pessoa = _cenario.PessoaExistente();
        _verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(
            DecisaoDeAcessoDeTeste.Permitida(PermissaoConfiguracao.AssinantesManter.Requisito));

        Result<ContatosDoAssinanteDto> resposta = await LerAsync(pessoa.Id);

        resposta.Value.Should().Be(new ContatosDoAssinanteDto(pessoa.Id, EmailDaPessoa, "94999990000"));
        await _verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Any<DecisaoPermitida>(), ResourceTiposConfiguracao.ContatosDeAssinante,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == pessoa.Id), false, Arg.Any<CancellationToken>());
    }

    private Task<Result<ContatosDoAssinanteDto>> LerAsync(Guid id) =>
        LerContatosDoAssinanteQueryHandler.Handle(new(_cenario.UnidadeDeOrigem.Id, id), _cenario.Repositorio, _verificador, CancellationToken.None);
}
