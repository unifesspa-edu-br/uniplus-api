namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ProjetorDaApuracaoTests
{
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Registrar_NumeroEntregue_RegistraSomenteQuandoPermitido(bool permitida)
    {
        Guid primeira = Guid.NewGuid(), segunda = Guid.NewGuid();
        DecisoesDeAcessoDeTeste pessoa = permitida ? new("teste", PermissaoSelecao.DadosInternosConsultar) : new("teste");
        ProjetorDaApuracao projetor = Projetor(pessoa);
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(_processo, DecisoesDeAcessoDeTeste.UnidadeDona, CancellationToken.None);
        await projetor.RegistrarAsync(decisoes, [Linha(primeira, "123"), Linha(segunda, null)], CancellationToken.None);
        string codigo = PermissaoSelecao.DadosInternosConsultar.Codigo;
        await pessoa.Verificador.Received(permitida ? 1 : 0).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(decisao => decisao.Registro.Permissao == codigo),
            ResourceTiposSelecao.Inscricao, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { primeira })), true, CancellationToken.None);
    }

    private static ProjetorDaApuracao Projetor(DecisoesDeAcessoDeTeste pessoa) =>
        new(new ProjetorDeItens(pessoa.Verificador, Substitute.For<IDecisoesDaRequisicao>()),
            new PortaDePermissaoPorPar<PermissaoSelecao>(), pessoa.Verificador);

    private static LinhaApurada Linha(Guid id, string? numero) => LinhaApurada.De(numero, new InscricaoNaoApurada(id, new DomainError("erro", "interno")));
}
