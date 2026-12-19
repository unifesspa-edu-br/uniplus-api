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
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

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
        DecisoesDaProjecao decisoes = await Projetor(pessoa.DesignadaA(_banca)).DecidirAsync(_processo, Ato(), CancellationToken.None);
        decisoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno).Should().Be(permitida);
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
        DecisoesDaProjecao decisoes = await Projetor(pessoa).DecidirAsync(_processo, Ato(), CancellationToken.None);
        decisoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Interno).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Registrar_NumeroEntregue_RegistraSomenteQuandoPermitido(bool permitida)
    {
        Guid primeira = Guid.NewGuid(), segunda = Guid.NewGuid();
        DecisoesDeAcessoDeTeste pessoa = permitida ? new("teste", PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao) : new("teste");
        ProjetorDaApuracao projetor = Projetor(pessoa.DesignadaA(_banca));
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(_processo, Ato(), CancellationToken.None);
        await projetor.RegistrarAsync(decisoes, [Linha(primeira, "123"), Linha(segunda, null)], CancellationToken.None);
        string codigo = PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Codigo;
        await pessoa.Verificador.Received(permitida ? 1 : 0).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(decisao => decisao.Registro.Permissao == codigo),
            ResourceTiposSelecao.Inscricao, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { primeira })), true, CancellationToken.None);
    }

    private static ProjetorDaApuracao Projetor(DecisoesDeAcessoDeTeste pessoa) =>
        new(new ProjetorDeItens(pessoa.Verificador, Substitute.For<IDecisoesDaRequisicao>()),
            pessoa.Verificador);

    private AtoAutorizadoDaBanca Ato()
    {
        Guid fase = Guid.NewGuid();
        return new(Guid.NewGuid(), new UnidadeDaFase(fase, DecisoesDeAcessoDeTeste.UnidadeDona), fase,
            VinculosDaBanca.From(fase, _banca).Value!);
    }

    private static LinhaApurada Linha(Guid id, string? numero) => LinhaApurada.De(numero, new InscricaoNaoApurada(id, new DomainError("erro", "interno")));
}
