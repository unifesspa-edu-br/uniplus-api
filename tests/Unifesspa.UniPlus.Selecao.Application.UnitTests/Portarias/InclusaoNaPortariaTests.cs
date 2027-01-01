namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class InclusaoNaPortariaTests
{
    [Fact]
    public async Task Incluir_ComTermoEnviado_GravaAPessoaEOContatoEPedeAVerificacao()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        TermoEnviadoNaInclusao termo = c.ComTermoAberto();

        (Result<PessoaIncluidaDto> resposta, IEnumerable<object> mensagens) = await c.IncluirAsync(termo: termo);

        resposta.Value!.SituacaoDoTermo!.Codigo.Should().Be("EM_VERIFICACAO");
        c.Portaria.Pessoas.Should().ContainSingle().Which.TermoId.Should().Be(termo.Id);
        mensagens.Should().HaveCount(2).And.Contain(new ConferirVerificacaoDoTermo(termo.Id));
        await c.Contatos.ReceivedWithAnyArgs(1).GravarAsync(default!, default);
        await c.Unidade.ReceivedWithAnyArgs(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Incluir_ComTermoVerificadoEmOutraPortaria_AproveitaSemPedirVerificacao()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.ComTermoVerificadoEmOutraPortaria();

        (Result<PessoaIncluidaDto> resposta, IEnumerable<object> mensagens) = await c.IncluirAsync();

        resposta.Value!.SituacaoDoTermo!.Codigo.Should().Be("VERIFICADO");
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Incluir_SemContaESemArquivo_RecusaAsDuasCoisasENadaGrava()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs((Unifesspa.UniPlus.Application.Abstractions.Authentication.ContaEncontrada?)null);

        (Result<PessoaIncluidaDto> resposta, _) = await c.IncluirAsync();

        Codigos(resposta).Should().Equal(PortariaErrorCodes.PessoaSemConta, PortariaErrorCodes.TermoObrigatorio);
        await NadaFoiGravado(c);
    }

    [Fact]
    public async Task Incluir_CpfETelefoneInvalidos_RecusaSemProcurarAConta()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();

        (Result<PessoaIncluidaDto> resposta, _) = await c.IncluirAsync(cpf: "111", telefone: "1");

        resposta.Errors.Select(e => e.Field).Should().Equal("cpf", "telefone");
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
        await c.Registro.ReceivedWithAnyArgs(1).RegistrarFinalAsync(default!, default, default, default);
    }

    [Fact]
    public async Task Incluir_QuemJaConstaComContaSemEmailInstitucional_SomaAsRecusas()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        TermoEnviadoNaInclusao primeiro = c.ComTermoAberto();
        await c.IncluirAsync(termo: primeiro);
        c.Unidade.ClearReceivedCalls();
        c.ContaCom("maria@provedor.test");
        TermoEnviadoNaInclusao segundo = c.ComTermoAberto();

        (Result<PessoaIncluidaDto> resposta, _) = await c.IncluirAsync(termo: segundo);

        Codigos(resposta).Should().Equal(PortariaErrorCodes.ContaSemEmailInstitucional, PortariaErrorCodes.PessoaJaConsta);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Incluir_ComTermoDeOutroEnvio_RecusaOTermo()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();

        (Result<PessoaIncluidaDto> resposta, _) = await c.IncluirAsync(termo: new TermoEnviadoNaInclusao(Guid.NewGuid(), "etiqueta"));

        Codigos(resposta).Should().Equal(PortariaErrorCodes.TermoInvalido);
        await NadaFoiGravado(c);
    }

    [Fact]
    public async Task Incluir_LimiteAtingido_SaiSoARecusaDoLimiteSemGravarNemAvisar()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        LimiteExcedido(c);

        (Result<PessoaIncluidaDto> resposta, IEnumerable<object> mensagens) = await c.IncluirAsync();

        Codigos(resposta).Should().Equal(ConsultaDeContaErrorCodes.LimiteDeConsultasExcedido);
        resposta.Errors[0].TempoRestante.Should().Be(TimeSpan.FromSeconds(90));
        mensagens.Should().BeEmpty();
        await NadaFoiGravado(c);
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Incluir_LimiteAtingidoComTelefoneInvalido_SaiSoARecusaDoLimite()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        LimiteExcedido(c);

        (Result<PessoaIncluidaDto> resposta, _) = await c.IncluirAsync(telefone: "1");

        Codigos(resposta).Should().Equal(ConsultaDeContaErrorCodes.LimiteDeConsultasExcedido);
        await NadaFoiGravado(c);
    }

    private static void LimiteExcedido(CenarioDaConsultaPorPortaria c) =>
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new LimiteDeConsultasExcedido(TimeSpan.FromSeconds(90)));

    private static IEnumerable<string> Codigos(Result<PessoaIncluidaDto> resposta) => resposta.Errors.Select(e => e.Error.Code);

    private static async Task NadaFoiGravado(CenarioDaConsultaPorPortaria c)
    {
        c.Portaria.Pessoas.Should().BeEmpty();
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
