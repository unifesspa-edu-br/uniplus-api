namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ProjetorDaApuracaoTests
{
    private readonly Guid _processo = Guid.NewGuid();
    private readonly Guid _banca = Guid.NewGuid();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Decidir_PermissaoDeParecer_ControlaNumero(bool permitida)
    {
        DecisoesDeAcessoDeTeste pessoa = permitida ? new("teste", PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao) : new("teste");
        Result<DecisaoPermitida> exercida = await Projetor(pessoa.DesignadaA(_banca)).DecidirAsync(_processo, Ato(), CancellationToken.None);
        exercida.IsSuccess.Should().Be(permitida);
        await pessoa.Verificador.Received(permitida ? 0 : 1).RegistrarDesfechoAsync(
            Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, CancellationToken.None);
    }

    [Fact]
    public async Task Decidir_BancaDaFase_UsaUnidadeDaFase()
    {
        Guid unidadeDaFase = Guid.NewGuid(), fase = Guid.NewGuid();
        AtoAutorizadoDaBanca ato = new(Guid.NewGuid(), new UnidadeDaFase(fase, unidadeDaFase), fase,
            VinculosDaBanca.From(fase, _banca).Value!);
        DecisoesDeAcessoDeTeste pessoa = new DecisoesDeAcessoDeTeste("teste", PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao).DesignadaA(_banca);
        await Projetor(pessoa).DecidirAsync(_processo, ato, CancellationToken.None);
        await pessoa.Verificador.Received(1).AvaliarAsync(Arg.Any<PermissionRequirement>(),
            Arg.Is<ResourceContext>(recurso => recurso.UnidadeProprietariaId == unidadeDaFase && recurso.ProcessoId == _processo
                && recurso.Banca != null && recurso.Banca.BancaId == _banca), CancellationToken.None);
    }

    [Fact]
    public async Task Decidir_SomenteDadosInternos_NegaNumero()
    {
        DecisoesDeAcessoDeTeste pessoa = new DecisoesDeAcessoDeTeste("teste", PermissaoSelecao.DadosInternosConsultar).DesignadaA(_banca);
        Result<DecisaoPermitida> exercida = await Projetor(pessoa).DecidirAsync(_processo, Ato(), CancellationToken.None);
        exercida.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
    }

    [Fact]
    public async Task Decidir_PessoaImpedida_DevolveARecusaPorImpedimento()
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
            Task.FromResult(DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Impedido, chamada.ArgAt<PermissionRequirement>(0))));
        ProjetorDaApuracao projetor = new(new ProjetorDeItens(verificador, Substitute.For<IDecisoesDaRequisicao>()),
            new AcessoAsInscricoesExibidas(verificador));
        Result<DecisaoPermitida> exercida = await projetor.DecidirAsync(_processo, Ato(), CancellationToken.None);
        exercida.Error!.Code.Should().Be(AcessoAoProcesso.ImpedidoPorInscricao.Code);
    }

    [Fact]
    public async Task Registrar_LinhasExibidas_RegistraCadaInscricaoComOuSemNumero()
    {
        Guid primeira = Guid.NewGuid(), segunda = Guid.NewGuid();
        DecisoesDeAcessoDeTeste pessoa = new("teste", PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao);
        ProjetorDaApuracao projetor = Projetor(pessoa.DesignadaA(_banca));
        Result<DecisaoPermitida> exercida = await projetor.DecidirAsync(_processo, Ato(), CancellationToken.None);
        await projetor.RegistrarAsync(exercida.Value!, [Linha(primeira, "123"), Linha(segunda, null)], CancellationToken.None);
        string codigo = PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Codigo;
        await pessoa.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(decisao => decisao.Registro.Permissao == codigo),
            ResourceTiposSelecao.Inscricao, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { primeira, segunda })), true, CancellationToken.None);
    }

    private static ProjetorDaApuracao Projetor(DecisoesDeAcessoDeTeste pessoa) =>
        new(new ProjetorDeItens(pessoa.Verificador, Substitute.For<IDecisoesDaRequisicao>()),
            new AcessoAsInscricoesExibidas(pessoa.Verificador));

    private AtoAutorizadoDaBanca Ato()
    {
        Guid fase = Guid.NewGuid();
        return new(Guid.NewGuid(), new UnidadeDaFase(fase, DecisoesDeAcessoDeTeste.UnidadeDona), fase,
            VinculosDaBanca.From(fase, _banca).Value!);
    }

    private static LinhaApurada Linha(Guid id, string? numero) => LinhaApurada.De(numero, new InscricaoNaoApurada(id, new DomainError("erro", "interno")));
}
