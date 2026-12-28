namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class ArmazenamentoDosTermosIndisponivelTests
{
    [Fact]
    public async Task IniciarEnvio_ArmazenamentoIndisponivel_RecusaSemGravar()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.Armazenamento.Disponivel.Returns(false);

        Result<EnvioDoTermoDto> resposta = await c.EnvioDoTermo.Handle(new(c.Processo, c.Portaria.Id, 100), CancellationToken.None);

        resposta.Error!.Code.Should().Be(PortariaErrorCodes.ArmazenamentoDosTermosIndisponivel);
        await c.Armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeEnvioAsync(default!, default!, default, default);
        await c.Termos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task ObterTermo_ArmazenamentoIndisponivel_RecusaSemGerarEndereco()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.Armazenamento.Disponivel.Returns(false);

        Result<EnderecoDoTermoDto> resposta = await c.LeituraDoTermo.Handle(new(c.Processo, c.Portaria.Id, pessoa.Id), CancellationToken.None);

        resposta.Error!.Code.Should().Be(PortariaErrorCodes.ArmazenamentoDosTermosIndisponivel);
        await c.Armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
