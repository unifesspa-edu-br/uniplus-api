namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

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

    [Fact(DisplayName = "Quem alcança a pessoa lê o texto e vê quem assinou o parecer dado por outra banca")]
    public async Task RelerAsync_ParecerDeOutraBanca_TextoEAssinatura()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.ComPareceres(ParecerDeOutraBanca(c));

        ParecerRelidoDto relido = (await c.Releitura().RelerAsync(c.PedidoDaReleitura(Eliminada), default)).Value!;

        relido.TextoComplementar.Should().Be(CenarioDoParecerDaClassificacao.Texto);
        relido.Parecer!.DecididoPorNome.Should().Be(PersonasDeTeste.NomeKevinCarvalho);
        (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens.Single(item => item.InscricaoId == c.Parecer.Pessoas[Eliminada])
            .Parecer!.TemTextoComplementar.Should().BeTrue();
    }

    [Fact(DisplayName = "A inscrição fora da competência da banca tem a resposta de algo que não existe, e nem o texto nem o nome são lidos")]
    public async Task RelerAsync_ForaDoAlcance_NaoEncontradoSemLeitura()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarComPareceresAsync();
        c.Alcancar(c.Parecer.Pessoas[..Eliminada]);

        Result<ParecerRelidoDto> foraDoAlcance = await c.Releitura().RelerAsync(c.PedidoDaReleitura(Eliminada), default);

        foraDoAlcance.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await c.Parecer.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
        await c.Parecer.Inscricoes.DidNotReceive().ObterResumosAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyList<Guid>>(),
            Arg.Is<DadosPessoaisLidosNaListagem>(static dados => dados.Nome), Arg.Any<CancellationToken>());
    }

    private static ParecerVigenteDaClassificacao ParecerDeOutraBanca(CenarioDaConsultaDosPareceres c)
    {
        ParecerVigenteDaClassificacao meu = c.Parecer.ParecerAnterior(c.Parecer.Calculo, Eliminada, texto: CenarioDoParecerDaClassificacao.Texto);
        ConteudoDoParecerDaClassificacao conteudo = new(meu.Parecer.MotivoId, ItensDoEditalDescumpridos.Criar(null, "itensDescumpridos").Value!, meu.Parecer.TextoComplementar);
        return new(ParecerDaClassificacao.Registrar(c.Parecer.Calculo,
            SituacaoDaPessoaNoCalculo.DasPessoas(c.Parecer.Calculo, [c.Parecer.Pessoas[Eliminada]]).Single(), Guid.CreateVersion7(), conteudo,
            new("conta-de-outra-banca", PersonasDeTeste.NomeKevinCarvalho, CenarioDoParecerDaClassificacao.Instante), null), meu.Avaliada);
    }
}
