namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class AtualizarEmailInstitucionalDaPessoaPortariaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atualizar_PessoaComOuSemBanca_PublicaQuandoTemDesignacao(bool temBanca)
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contatos.GravarEmailInstitucionalAsync(default, default!, default!, default).ReturnsForAnyArgs(true);
        if (temBanca) c.EmBanca(pessoa, c.Portaria.Id);
        (Result resultado, IEnumerable<object> mensagens) = await c.AtualizacaoDeEmail.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, CenarioDaConsultaPorPortaria.CpfFicticio), default);
        resultado.IsSuccess.Should().BeTrue();
        if (!temBanca) mensagens.Should().BeEmpty();
        else mensagens.Should().ContainSingle().Which.Should().BeOfType<RefazerConvitesDasBancas>().Which.BancaIds.Should().Equal(c.Analise);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atualizar_RecusaOuFalhaAoGravar_NaoPublica(bool recusa)
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contatos.GravarEmailInstitucionalAsync(default, default!, default!, default).ReturnsForAnyArgs(true);
        c.EmBanca(pessoa, c.Portaria.Id);
        if (!recusa) c.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException());
        (Result resultado, IEnumerable<object> mensagens) = await c.AtualizacaoDeEmail.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, recusa ? "inválido" : CenarioDaConsultaPorPortaria.CpfFicticio), default);
        resultado.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty();
        if (!recusa) await c.Unidade.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Atualizar_CpfInvalido_RecusaSemBuscar()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        Result resultado = await Atualizar(c, pessoa, "inválido");
        resultado.Errors.Select(e => e.Field).Should().Equal("cpf");
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
    }

    [Fact]
    public async Task Atualizar_PessoaRetirada_RecusaSemBuscar()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Portaria.Retirar(pessoa.Id, new("emissor", "autora"), DateTimeOffset.UtcNow);
        Result resultado = await Atualizar(c, pessoa);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.PessoaRetirada);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
    }

    [Fact]
    public async Task Atualizar_PessoaRetiradaECpfInvalido_AcumulaRecusasSemBuscar()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Portaria.Retirar(pessoa.Id, new("emissor", "autora"), DateTimeOffset.UtcNow);
        Result resultado = await Atualizar(c, pessoa, "inválido");
        resultado.Errors.Select(e => e.Field).Should().Equal("pessoaId", "cpf");
        resultado.Errors[0].Error.Code.Should().Be(PortariaErrorCodes.PessoaRetirada);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
        await c.Registro.Received(1).RegistrarFinalAsync(Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, default);
    }

    [Fact]
    public async Task Atualizar_SemPermissao_NaoBuscaConta()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.PodeDesignar = false;
        (await Atualizar(c, pessoa)).IsFailure.Should().BeTrue();
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
    }

    [Fact]
    public async Task Atualizar_SemConta_Recusa()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs((ContaEncontrada?)null);
        Result resultado = await Atualizar(c, pessoa);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.PessoaSemConta);
    }

    [Fact]
    public async Task Atualizar_ContaDiferenteESemEmail_AcumulaRecusasSemGravar()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs(new ContaEncontrada("outro", "outra", "Pessoa", null));
        Result resultado = await Atualizar(c, pessoa);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.ContaDiferenteDaPessoa, PortariaErrorCodes.ContaSemEmailInstitucional);
        resultado.Errors.Select(e => e.Field).Should().Equal("cpf", "cpf");
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarEmailInstitucionalAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Atualizar_ContaDiferenteComEmail_NaoGrava()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs(new ContaEncontrada("outro", "outra", "Pessoa", "pessoa@instituicao.test"));
        Result resultado = await Atualizar(c, pessoa);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.ContaDiferenteDaPessoa);
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarEmailInstitucionalAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Atualizar_ContaSemEmailInstitucional_NaoGrava()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.ContaCom(null);
        Result resultado = await Atualizar(c, pessoa);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.ContaSemEmailInstitucional);
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarEmailInstitucionalAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Atualizar_SemContato_Recusa()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contatos.ExisteAsync(default, default!, default).ReturnsForAnyArgs(false);
        Result resultado = await Atualizar(c, pessoa);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.PessoaSemContato);
        await c.Contas.Received(1).ObterAsync(Arg.Any<Cpf>(), default);
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarEmailInstitucionalAsync(default, default!, default!, default);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Atualizar_SemContatoComContaDiferenteESemEmail_AcumulaRecusas()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contatos.ExisteAsync(default, default!, default).ReturnsForAnyArgs(false);
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs(new ContaEncontrada("outro", "outra", "Pessoa", null));
        Result resultado = await Atualizar(c, pessoa);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.PessoaSemContato, PortariaErrorCodes.ContaDiferenteDaPessoa, PortariaErrorCodes.ContaSemEmailInstitucional);
        resultado.Errors.Select(e => e.Field).Should().Equal("pessoaId", "cpf", "cpf");
        await c.Contas.Received(1).ObterAsync(Arg.Any<Cpf>(), default);
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarEmailInstitucionalAsync(default, default!, default!, default);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Atualizar_SemContatoESemConta_AcumulaRecusas()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contatos.ExisteAsync(default, default!, default).ReturnsForAnyArgs(false);
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs((ContaEncontrada?)null);
        Result resultado = await Atualizar(c, pessoa);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.PessoaSemContato, PortariaErrorCodes.PessoaSemConta);
        resultado.Errors.Select(e => e.Field).Should().Equal("pessoaId", "cpf");
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarEmailInstitucionalAsync(default, default!, default!, default);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Atualizar_ContatoRemovidoDepoisDaConferencia_RecusaSemSalvar()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contatos.ExisteAsync(default, default!, default).ReturnsForAnyArgs(true);
        c.Contatos.GravarEmailInstitucionalAsync(default, default!, default!, default).ReturnsForAnyArgs(false);
        Result resultado = await Atualizar(c, pessoa);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.PessoaSemContato);
        await c.Contatos.Received(1).GravarEmailInstitucionalAsync(c.Processo, pessoa.Pessoa, Arg.Any<Email>(), default);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Atualizar_PessoaMudouNaTrava_Descarta()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contatos.When(r => r.TravarAsync(Arg.Any<Guid>(), pessoa.Pessoa, Arg.Any<CancellationToken>())).Do(_ => c.MudarDeAnalise(pessoa));
        (await Atualizar(c, pessoa)).IsFailure.Should().BeTrue();
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarEmailInstitucionalAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Atualizar_Repeticao_GravaOMesmoEmail()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contatos.GravarEmailInstitucionalAsync(default, default!, default!, default).ReturnsForAnyArgs(true);
        (await Atualizar(c, pessoa)).IsSuccess.Should().BeTrue();
        (await Atualizar(c, pessoa)).IsSuccess.Should().BeTrue();
        await c.Contatos.Received(2).GravarEmailInstitucionalAsync(c.Processo, pessoa.Pessoa, Arg.Is<Email>(e => e.Valor == "maria@instituicao.test"), default);
    }

    [Fact]
    public async Task Atualizar_ConflitoAoSalvar_Descarta()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contatos.GravarEmailInstitucionalAsync(default, default!, default!, default).ReturnsForAnyArgs(true);
        c.Unidade.SalvarAlteracoesAsync(default).ThrowsAsyncForAnyArgs(new DbUpdateConcurrencyException());
        (await Atualizar(c, pessoa)).Error!.Code.Should().Be(PortariaErrorCodes.ContatoAlteradoAoMesmoTempo);
        c.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Atualizar_LimiteAtingido_RecusaSoDoLimiteSemGravarNemAvisar()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        LimiteExcedido(c);

        (Result resultado, IEnumerable<object> mensagens) = await c.AtualizacaoDeEmail.Handle(
            new(c.Processo, c.Portaria.Id, pessoa.Id, CenarioDaConsultaPorPortaria.CpfFicticio), default);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ConsultaDeContaErrorCodes.LimiteDeConsultasExcedido);
        resultado.Errors[0].TempoRestante.Should().Be(TimeSpan.FromSeconds(90));
        mensagens.Should().BeEmpty();
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarEmailInstitucionalAsync(default, default!, default!, default);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await c.Registro.Received(1).RegistrarFinalAsync(
            Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, default);
    }

    [Fact]
    public async Task Atualizar_SemContatoELimiteAtingido_SaiSoARecusaDoLimite()
    {
        (CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) = Criar();
        c.Contatos.ExisteAsync(default, default!, default).ReturnsForAnyArgs(false);
        LimiteExcedido(c);

        Result resultado = await Atualizar(c, pessoa);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ConsultaDeContaErrorCodes.LimiteDeConsultasExcedido);
        await c.Contatos.DidNotReceiveWithAnyArgs().GravarEmailInstitucionalAsync(default, default!, default!, default);
    }

    [Fact]
    public void ToString_ComCpf_NaoMostraCpf()
    {
        AtualizarEmailInstitucionalDaPessoaCommand comando = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), CenarioDaConsultaPorPortaria.CpfFicticio);
        comando.ToString().Should().NotContain(CenarioDaConsultaPorPortaria.CpfFicticio);
    }

    private static void LimiteExcedido(CenarioDaConsultaPorPortaria c) =>
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new LimiteDeConsultasExcedido(TimeSpan.FromSeconds(90)));

    private static (CenarioDaConsultaPorPortaria, PessoaDaPortaria) Criar()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        return (c, c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado));
    }

    private static async Task<Result> Atualizar(CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa, string? cpf = CenarioDaConsultaPorPortaria.CpfFicticio) =>
        (await c.AtualizacaoDeEmail.Handle(new(c.Processo, c.Portaria.Id, pessoa.Id, cpf), default)).Resposta;
}
