namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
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
    private readonly Guid _banca = Guid.NewGuid();
    private readonly Guid _processo = Guid.NewGuid();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Decidir_PermissaoInterna_ControlaNumero(bool permitida)
    {
        DecisoesDeAcessoDeTeste pessoa = permitida ? new("teste", PermissaoSelecao.DadosInternosConsultar) : new("teste");
        DecisoesDaProjecao decisoes = await Projetor(pessoa).DecidirAsync(_processo, DecisoesDeAcessoDeTeste.UnidadeDona, CancellationToken.None);
        ProjetorDaApuracao.NumeroConsultavel(decisoes).Should().Be(permitida);
    }

    [Fact]
    public async Task Registrar_InscricoesDaPagina_UsaPermissaoDaBanca()
    {
        Guid fase = Guid.NewGuid(), primeira = Guid.NewGuid(), segunda = Guid.NewGuid();
        DecisoesDeAcessoDeTeste pessoa = new DecisoesDeAcessoDeTeste("teste", PermissaoSelecao.LotesDoRetornoDoInepConsultar).DesignadaA(_banca);
        AtoAutorizadoDaBanca ato = new(Guid.NewGuid(), new UnidadeDaFase(fase, DecisoesDeAcessoDeTeste.UnidadeDona), fase,
            VinculosDaBanca.From(fase, _banca).Value!);
        LinhaApurada[] pagina = [Linha(primeira), Linha(segunda)];
        string codigo = PermissaoSelecao.LotesDoRetornoDoInepConsultar.Codigo;
        await Projetor(pessoa).RegistrarAsync(_processo, ato, pagina, CancellationToken.None);
        await pessoa.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(decisao => decisao.Registro.Permissao == codigo),
            ResourceTiposSelecao.Inscricao, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { primeira, segunda })), true, CancellationToken.None);
    }

    private static ProjetorDaApuracao Projetor(DecisoesDeAcessoDeTeste pessoa) =>
        new(new ProjetorDeItens(pessoa.Verificador, Substitute.For<IDecisoesDaRequisicao>()),
            new PortaDePermissaoPorPar<PermissaoSelecao>(), pessoa.Verificador);

    private static LinhaApurada Linha(Guid id) => LinhaApurada.De(null, new InscricaoNaoApurada(id, new DomainError("erro", "interno")));
}
