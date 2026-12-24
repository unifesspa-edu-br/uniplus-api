namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ReleituraDoParecerTests
{
    private const int Eliminada = CenarioDoParecerDaClassificacao.Eliminada;

    [Fact(DisplayName = "A banca relê o texto do parecer que deu, depois de registrado o acesso à inscrição")]
    public async Task RelerAsync_ParecerDaPropriaBanca_RegistraEDecifra()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarComPareceresAsync();

        ParecerRelidoDto relido = (await c.Releitura().RelerAsync(c.PedidoDaReleitura(Eliminada), default)).Value!;

        relido.TextoComplementar.Should().Be(CenarioDoParecerDaClassificacao.Texto);
        relido.NumeroInscricao.Should().Be(c.Numero(Eliminada));
        Received.InOrder(() =>
        {
            _ = c.Acesso.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == c.Parecer.Pessoas[Eliminada]), true, Arg.Any<CancellationToken>());
            _ = c.Parecer.Cifrador.DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Se o registro do acesso falha, o texto não é decifrado")]
    public async Task RelerAsync_RegistroFalha_NaoDecifra()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarComPareceresAsync();
        c.Acesso.RegistrarParaCadaAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("falha")));

        await FluentActions.Awaiting(() => c.Releitura().RelerAsync(c.PedidoDaReleitura(Eliminada), default)).Should().ThrowAsync<InvalidOperationException>();

        await c.Parecer.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
    }

    [Fact(DisplayName = "O parecer de outra banca e a inscrição fora da competência têm a mesma resposta de algo que não existe")]
    public async Task RelerAsync_OutraBancaOuForaDoAlcance_NaoEncontrado()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarComPareceresAsync();
        PedidoDeReleitura pedido = c.PedidoDaReleitura(Eliminada);
        c.Alcancar(c.Parecer.Pessoas[..Eliminada]);
        Result<ParecerRelidoDto> foraDoAlcance = await c.Releitura().RelerAsync(pedido, default);
        c.Alcancar(c.Parecer.Pessoas);
        c.ComPareceres(ParecerDeOutraBanca(c));

        Result<ParecerRelidoDto> deOutraBanca = await c.Releitura().RelerAsync(pedido, default);

        deOutraBanca.Error.Should().Be(foraDoAlcance.Error);
        await c.Parecer.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
        (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens.Single(item => item.InscricaoId == c.Parecer.Pessoas[Eliminada]).Parecer!.TemTextoComplementar.Should().BeFalse();
    }

    private static ParecerVigente ParecerDeOutraBanca(CenarioDaConsultaDosPareceres c)
    {
        ParecerVigente meu = c.Parecer.ParecerAnterior(c.Parecer.Calculo, Eliminada, texto: CenarioDoParecerDaClassificacao.Texto);
        ConteudoDoParecerDaClassificacao conteudo = new(meu.Parecer.MotivoId, ItensDoEditalDescumpridos.Criar(null).Value!, meu.Parecer.TextoComplementar);
        return new(ParecerDaClassificacao.Registrar(c.Parecer.Calculo,
            SituacaoDaPessoaNoCalculo.DasPessoas(c.Parecer.Calculo, [c.Parecer.Pessoas[Eliminada]]).Single(), Guid.CreateVersion7(), conteudo,
            new("conta-de-outra-banca", null, CenarioDoParecerDaClassificacao.Instante), null), meu.Avaliada);
    }
}
