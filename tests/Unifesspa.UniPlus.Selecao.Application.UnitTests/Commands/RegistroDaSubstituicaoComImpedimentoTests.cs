namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed partial class RegistroDaSubstituicaoNaBancaTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrar_SubstitutaAvaliou_RecusaSemGravar(bool portaria)
    {
        Cenario c = await ComRecursoAsync(portaria);
        c.Recursos.Avaliaram(Substituta(portaria));
        Result<Guid> resultado = await c.Registrar();
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstituicaoNaoPermitida);
        resultado.Errors[0].Field.Should().BeNull();
        await c.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        c.Repositorio.DidNotReceiveWithAnyArgs().AdicionarSubstituicao(default!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrar_AvaliacaoDesconhecida_Recusa(bool portaria)
    {
        Cenario c = await ComRecursoAsync(portaria);
        c.Recursos.Avaliaram();
        (await c.Registrar()).Errors.Select(e => e.Error.Code).Should().Equal(ComposicaoDaBancaErrorCodes.SubstituicaoNaoPermitida);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrar_SubstitutaNaoAvaliou_Aceita(bool portaria)
    {
        Cenario c = await ComRecursoAsync(portaria);
        c.Recursos.Avaliaram(new PessoaDaBanca("emissor", "pessoa-diferente"));
        (await c.Registrar()).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrar_OutroIntegranteAvaliou_SubstituicaoAceita(bool portaria)
    {
        Cenario c = await ComRecursoAsync(portaria);
        PessoaDaBanca outra = new("emissor", "integrante");
        DesignacaoNaBanca titular = c.Criar(TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante);
        DesignacaoNaBanca suplente = c.Criar(TitularidadeNaBanca.Suplente, FuncaoNaBanca.Integrante);
        DesignacaoNaBanca integrante = DesignacaoNaBanca.Criar(c.Comando.BancaId, outra, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Integrante, c.Comando.Dados.Inicio.AddDays(-1), c.Comando.Dados.Fim.AddDays(1));
        integrante.Designar(Guid.NewGuid(), Guid.NewGuid(), outra, c.Comando.Dados.Inicio.AddDays(-1));
        c.Compor(titular, suplente, integrante);
        c.Comando = c.Comando with { SubstituidaId = titular.Id, Substituta = portaria ? c.Comando.Substituta : new(suplente.Id, null) };
        c.Recursos.Avaliaram(outra);
        (await c.Registrar()).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrar_BancaSemDeclaracao_Aceita(bool portaria)
    {
        Cenario c = await ComRecursoAsync(portaria, impede: false);
        c.Recursos.Avaliaram(Substituta(portaria));
        (await c.Registrar()).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrar_RecursoDecidido_Aceita(bool portaria)
    {
        Cenario c = await ComRecursoAsync(portaria);
        MotivoDeDecisaoDoProcesso motivo = c.Recursos.Motivo(SentidoDoMotivo.Desfavoravel);
        c.Recursos.Escolher(motivo);
        c.Recursos.Avaliaram(new PessoaDaBanca("emissor", "pessoa-diferente"));
        await c.Recursos.VotarPropostaAsync(SentidoDoMotivo.Desfavoravel);
        (await c.Recursos.DecidirAsync(motivo.MotivoDeDecisaoOrigemId)).IsSuccess.Should().BeTrue();
        c.Recursos.Avaliaram(Substituta(portaria));
        (await c.Registrar()).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrar_ImpedimentoEOutroErro_SomaAsRecusas(bool portaria)
    {
        Cenario c = await ComRecursoAsync(portaria);
        c.Recursos.Avaliaram(Substituta(portaria));
        c.Comando = c.Comando with { Dados = c.Comando.Dados with { Motivo = "motivo\0inválido" } };
        (await c.Registrar()).Errors.Select(e => e.Error.Code).Should().Equal(
            ComposicaoDaBancaErrorCodes.SubstituicaoNaoPermitida, ComposicaoDaBancaErrorCodes.MotivoInvalido);
    }

    private static PessoaDaBanca Substituta(bool portaria) => new("emissor", portaria ? "outra" : "conta");

    private static async Task<Cenario> ComRecursoAsync(bool portaria, bool impede = true)
    {
        CenarioDaBancaQueJulga recursos = CenarioDaBancaQueJulga.DeUmaChamada(impede);
        Cenario c = await Cenario.ComBancaParaleraAsync(comSuplente: true, suplentesDeclarados: 2, recursos);
        c.Atuacoes.ObterEmOutrasBancasAsync(default, default, default!, default!, default).ReturnsForAnyArgs([]);
        c.Recursos.Julgamentos.ListarEncaminhadosABancaAsync(default, default, default).ReturnsForAnyArgs([recursos.Julgamento]);
        if (portaria) { c.Comando = c.ComSuplenteDaPortaria(c.Comando.SubstituidaId, "outra"); }
        return c;
    }
}
