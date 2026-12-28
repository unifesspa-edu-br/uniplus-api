namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class RetiradaEDetalheDaPortariaTests
{
    [Fact]
    public async Task Retirar_QuemNuncaFoiDesignado_ApagaAPessoaOContatoEOTermo()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);

        (Result resposta, IEnumerable<object> mensagens) = await RetirarAsync(c, pessoa);

        resposta.IsSuccess.Should().BeTrue();
        c.Portaria.Pessoas.Should().BeEmpty();
        c.Portarias.Received(1).Excluir(pessoa);
        await c.Contatos.ReceivedWithAnyArgs(1).RemoverAsync(default, default!, default);
        await c.Portarias.DidNotReceiveWithAnyArgs().ListarAsync(default, default);
        c.Termos.ReceivedWithAnyArgs(1).Remover(default!);
        mensagens.Should().ContainSingle().Which.Should().BeOfType<RemoverArquivosDosTermosDaBanca>()
            .Which.Chaves.Should().ContainSingle();
    }

    [Fact]
    public async Task Retirar_QuemJaFoiDesignado_MarcaARetiradaEConservaContatoETermo()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.Atuacoes.ConstaEmDesignacaoDaPortariaAsync(default, default!, default).ReturnsForAnyArgs(true);

        (Result resposta, IEnumerable<object> mensagens) = await RetirarAsync(c, pessoa);

        resposta.IsSuccess.Should().BeTrue();
        c.Portaria.Pessoas.Should().ContainSingle().Which.Retirada.Should().BeTrue();
        c.Portarias.DidNotReceiveWithAnyArgs().Excluir(default!);
        await c.Contatos.DidNotReceiveWithAnyArgs().RemoverAsync(default, default!, default);
        c.Termos.DidNotReceiveWithAnyArgs().Remover(default!);
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Retirar_ComAPessoaMudadaDeAnaliseDepoisDaTrava_RecusaSemGravar()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.MudarDeAnaliseNaTrava(pessoa);

        (Result resposta, IEnumerable<object> mensagens) = await RetirarAsync(c, pessoa);

        resposta.Error!.Code.Should().Be(ConcorrenciaErrorCodes.Conflito);
        c.Portaria.Pessoas.Should().ContainSingle().Which.Retirada.Should().BeFalse();
        mensagens.Should().BeEmpty();
        await c.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Retirar_QuemEstaEmBancaPorEstaPortaria_RecusaNomeandoABanca(bool emMontagem)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.EmBanca(pessoa, c.Portaria.Id, emMontagem);

        (Result resposta, _) = await RetirarAsync(c, pessoa);

        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(PortariaErrorCodes.PessoaEmBancaNaoEncerrada);
        resposta.Errors[0].Error.Message.Should().Contain("«");
        c.Portaria.Pessoas.Should().ContainSingle().Which.Retirada.Should().BeFalse();
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Retirar_QuemEstaEmBancaPorOutraPortaria_Retira()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.EmBanca(pessoa, Guid.NewGuid());

        (Result resposta, _) = await RetirarAsync(c, pessoa);

        resposta.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Retirar_QuemEstaEmBancaEncerrada_Retira()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.EmBanca(pessoa, c.Portaria.Id);
        c.ComABancaEncerrada();

        (Result resposta, _) = await RetirarAsync(c, pessoa);

        resposta.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Obter_TrazAsBancasDaPessoaERegistraALeituraDela()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        Guid outraPortaria = Guid.NewGuid();
        c.EmBanca(pessoa, outraPortaria, emMontagem: true);
        Result<PortariaNaRevisao> resposta = await c.Detalhe.Handle(new(c.Processo, c.Portaria.Id), CancellationToken.None);

        PessoaDaPortariaDto lida = resposta.Value!.Portaria.Pessoas.Should().ContainSingle().Which;
        BancaDaPessoaDto banca = lida.Bancas.Should().ContainSingle().Which;
        (banca.PortariaId, banca.Situacao.Codigo).Should().Be((outraPortaria, "EM_MONTAGEM"));
        banca.Nome.Should().NotBeNullOrWhiteSpace();
        resposta.Value.Revisao.Numero.Should().Be(7);
        await c.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Any<Unifesspa.UniPlus.Authorization.Contracts.DecisaoPermitida>(), ResourceTiposSelecao.PessoaDaPortaria,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == pessoa.Id), false, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(SituacaoDoArquivoDoCandidato.Verificado, true)]
    [InlineData(SituacaoDoArquivoDoCandidato.Recusado, false)]
    public async Task Obter_SoQuemTemOTermoVerificadoPodeSerEscolhido(SituacaoDoArquivoDoCandidato situacao, bool pode)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.ComPessoa(situacao);

        Result<PortariaNaRevisao> resposta = await c.Detalhe.Handle(new(c.Processo, c.Portaria.Id), CancellationToken.None);

        PessoaDaPortariaDto lida = resposta.Value!.Portaria.Pessoas.Should().ContainSingle().Which;
        lida.PodeSerEscolhida.Should().Be(pode);
        (lida.MotivoDaRecusaDoTermo is null).Should().Be(pode);
    }

    [Fact]
    public async Task Obter_SemPermissaoDeDesignar_NaoLeDadoDePessoa()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.PodeDesignar = false;

        Result<PortariaNaRevisao> resposta = await c.Detalhe.Handle(new(c.Processo, c.Portaria.Id), CancellationToken.None);

        resposta.IsFailure.Should().BeTrue();
        await c.Contatos.DidNotReceiveWithAnyArgs().ListarAsync(default, default!, default);
    }

    [Fact]
    public async Task Obter_PortariaDeOutraUnidade_NaoLeAVersaoNemAsPessoas()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.Portarias.ListarAnalisesAsync(default, default, default).ReturnsForAnyArgs([Guid.NewGuid()]);

        Result<PortariaNaRevisao> resposta = await c.Detalhe.Handle(new(c.Processo, c.Portaria.Id), CancellationToken.None);

        resposta.Error!.Code.Should().Be(PortariaErrorCodes.NaoEncontrada);
        await c.Portarias.DidNotReceiveWithAnyArgs().ObterVersaoAsync(default, default, default);
        await c.Portarias.DidNotReceiveWithAnyArgs().ObterComPessoasDasAnalisesAsync(default, default, default!, default);
    }

    private static Task<(Result Resposta, IEnumerable<object> Mensagens)> RetirarAsync(
        CenarioDaConsultaPorPortaria c, PessoaDaPortaria pessoa) =>
        c.Retirada.Handle(new(c.Processo, c.Portaria.Id, pessoa.Id), CancellationToken.None);
}
