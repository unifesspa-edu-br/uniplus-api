namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConsultaDosPareceres;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class NomeNaConsultaDosPareceresTests
{
    private const int Eliminada = CenarioDoParecerDaClassificacao.Eliminada;

    [Fact(DisplayName = "A lista traz o nome de cada pessoa, lido depois de registrado o acesso")]
    public async Task ListarAsync_NomePermitido_LidoDepoisDoRegistro()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();

        IReadOnlyList<InscricaoComParecerDto> itens = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens;

        itens.Should().OnlyContain(item => item.Nome == CenarioDaConsultaDosPareceres.Nome(Array.IndexOf(c.Parecer.Pessoas, item.InscricaoId)));
        Received.InOrder(() =>
        {
            _ = c.Acesso.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.Inscricao,
                Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
            _ = LeituraDosNomes(c);
        });
    }

    [Fact(DisplayName = "Se o registro do acesso falha, nem a lista nem a consulta de uma inscrição leem o nome")]
    public async Task ListarERelerAsync_RegistroFalha_NomeNaoLido()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.Acesso.RegistrarParaCadaAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("falha")));

        await FluentActions.Awaiting(() => c.Consulta().ListarAsync(c.Pedido(), default)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => c.Releitura().RelerAsync(c.PedidoDaReleitura(Eliminada), default)).Should().ThrowAsync<InvalidOperationException>();

        await LeituraDosNomes(c.Parecer.Inscricoes.DidNotReceive(), c);
    }

    [Fact(DisplayName = "O nome não vem nem é lido quando uma versão publicada não permite mostrá-lo")]
    public async Task ListarERelerAsync_VersaoQueNaoPermite_SemNome()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        c.PublicarONomeComo("IDENTIFICADOR", null);

        IReadOnlyList<InscricaoComParecerDto> itens = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens;
        ParecerRelidoDto relido = (await c.Releitura().RelerAsync(c.PedidoDaReleitura(Eliminada), default)).Value!;

        itens.Should().OnlyContain(static item => item.Nome == null && item.NumeroInscricao != null);
        relido.Nome.Should().BeNull();
        await LeituraDosNomes(c.Parecer.Inscricoes.DidNotReceive(), c);
    }

    [Fact(DisplayName = "Quem está fora da competência da banca não aparece na lista, e o nome dessas pessoas não é lido")]
    public async Task ListarAsync_ForaDoAlcance_SemPessoaNemNome()
    {
        CenarioDaConsultaDosPareceres c = await CenarioDaConsultaDosPareceres.CriarAsync();
        Guid[] alcancadas = c.Parecer.Pessoas[..2];
        c.Alcancar(alcancadas);

        IReadOnlyList<InscricaoComParecerDto> itens = (await c.Consulta().ListarAsync(c.Pedido(), default)).Value!.Itens;

        itens.Select(static item => item.InscricaoId).Should().BeEquivalentTo(alcancadas);
        await c.Parecer.Inscricoes.Received(1).ObterResumosAsync(c.Parecer.ProcessoId,
            Arg.Is<IReadOnlyList<Guid>>(ids => ids.Order().SequenceEqual(alcancadas.Order())),
            Arg.Is<DadosPessoaisLidosNaListagem>(static dados => dados.Nome && !dados.Cpf), Arg.Any<CancellationToken>());
    }

    private static Task<IReadOnlyList<ResumoDaInscricaoDoProcesso>> LeituraDosNomes(CenarioDaConsultaDosPareceres c) =>
        LeituraDosNomes(c.Parecer.Inscricoes, c);

    private static Task<IReadOnlyList<ResumoDaInscricaoDoProcesso>> LeituraDosNomes(IInscricaoRepository inscricoes, CenarioDaConsultaDosPareceres c) =>
        inscricoes.ObterResumosAsync(c.Parecer.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(),
            Arg.Is<DadosPessoaisLidosNaListagem>(static dados => dados.Nome), Arg.Any<CancellationToken>());
}
