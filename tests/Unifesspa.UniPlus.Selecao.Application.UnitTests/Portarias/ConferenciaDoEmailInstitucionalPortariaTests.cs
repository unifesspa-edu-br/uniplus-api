namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class ConferenciaDoEmailInstitucionalPortariaTests
{
    [Theory]
    [InlineData(false, true, false, "pessoaId,cpf")]
    [InlineData(true, false, false, "pessoaId")]
    [InlineData(true, true, false, "pessoaId,cpf")]
    [InlineData(true, true, true, "pessoaId,cpf")]
    [InlineData(false, true, true, "cpf")]
    public async Task Atualizar_RecusasIndependentes_RegistraSemBuscar(bool retirada, bool cpfInvalido, bool contato, string campos)
    {
        ArgumentNullException.ThrowIfNull(campos);
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.Contatos.ExisteAsync(default, default!, default).ReturnsForAnyArgs(contato);
        if (retirada) c.Portaria.Retirar(pessoa.Id, new("emissor", "autora"), DateTimeOffset.UtcNow);
        Result resultado = (await c.AtualizacaoDeEmail.Handle(new(c.Processo, c.Portaria.Id, pessoa.Id,
            cpfInvalido ? "inválido" : CenarioDaConsultaPorPortaria.CpfFicticio), default)).Resposta;
        resultado.Errors.Select(e => e.Field).Should().Equal(campos.Split(','));
        if (retirada) resultado.Errors[0].Error.Code.Should().Be(PortariaErrorCodes.PessoaRetirada);
        if (!retirada && !contato) resultado.Errors[0].Error.Code.Should().Be(PortariaErrorCodes.PessoaSemContato);
        await c.Contas.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
        await c.Registro.Received(1).RegistrarFinalAsync(Arg.Any<RegistroDecisaoAcesso>(), SituacaoDaBuscaDeConta.BuscaNaoExecutada, null, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Atualizar_ConsultaDaPessoa_RegistraAPortariaEUnidadeDaAnalise(bool etapa)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar(etapa);
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.Contatos.ExisteAsync(default, default!, default).ReturnsForAnyArgs(true);
        await c.AtualizacaoDeEmail.Handle(new(c.Processo, c.Portaria.Id, pessoa.Id, CenarioDaConsultaPorPortaria.CpfFicticio), default);
        Guid unidade = etapa ? c.UnidadeDaEtapa : c.UnidadeDaFase;
        await c.Registro.Received(1).RegistrarInicioAsync(Arg.Is<RegistroDecisaoAcesso>(r => r.ResourceId == c.Portaria.Id), default);
        await c.Verificador.Received(1).AvaliarAsync(Arg.Any<PermissionRequirement>(),
            Arg.Is<ResourceContext>(r => r.ResourceId == c.Portaria.Id && r.UnidadeProprietariaId == unidade), default);
    }

    [Fact]
    public async Task Retirar_PessoaComDesignacao_TravaAntesDeMarcar()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        PessoaDaPortaria pessoa = c.ComPessoa(SituacaoDoArquivoDoCandidato.Verificado);
        c.Atuacoes.ConstaEmDesignacaoDaPortariaAsync(default, default!, default).ReturnsForAnyArgs(true);
        c.Contatos.When(x => x.TravarAsync(c.Processo, pessoa.Pessoa, default)).Do(_ => pessoa.Retirada.Should().BeFalse());
        (Result resposta, _) = await c.Retirada.Handle(new(c.Processo, c.Portaria.Id, pessoa.Id), default);
        resposta.IsSuccess.Should().BeTrue();
        pessoa.Retirada.Should().BeTrue();
        await c.Contatos.Received(1).TravarAsync(c.Processo, pessoa.Pessoa, default);
    }
}
