namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDoCicloNovoNaConferencia;

/// <summary>
/// O ciclo novo declarado no pedido, conferido junto das condições da retificação sobre o que a execução já fez: o item que o
/// pedido tem de declarar e não declarou, o declarado sem preliminar publicado e aberto, o declarado acima do mínimo, a ordem
/// das recusas e a gravação dos itens na ordem da identidade.
/// </summary>
public sealed class CicloNovoNaConferenciaDasCondicoesDaRetificacaoTests
{
    [Fact(DisplayName = "O prazo que muda a fase do preliminar aberto, sem o ciclo declarado, é recusado sem campo e com o nome da cópia publicada")]
    public async Task PrazoMudado_SemDeclarar_RecusaSemCampoComONomeDaVersaoPublicada()
    {
        CenarioDoCicloNovoNaConferencia cenario = ComPreliminarAberto();

        CondicoesConferidas condicoes = await cenario.ConferirAsync();

        FieldError recusa = condicoes.CiclosNovos.Should().ContainSingle().Subject;
        recusa.Field.Should().BeNull();
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
        recusa.Error.Message.Should().Contain($"'{NomeDoTipoNaVersaoPublicada}'").And.Contain("na fase");
    }

    [Fact(DisplayName = "O preliminar declarado atende o piso e não gera recusa de ciclo novo")]
    public async Task PreliminarDeclarado_AtendeOPiso()
    {
        CenarioDoCicloNovoNaConferencia cenario = ComPreliminarAberto();

        CondicoesConferidas condicoes = await cenario.ConferirAsync(DaFase("PRELIMINAR"));

        condicoes.CiclosNovos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O ciclo declarado acima do mínimo é aceito quando o preliminar está publicado e aberto")]
    public async Task DeclaradoAcimaDoMinimo_EAceito()
    {
        CenarioDoCicloNovoNaConferencia cenario = ComPreliminarAberto(diasAMaisNoTermino: 0);

        CondicoesConferidas condicoes = await cenario.ConferirAsync(DaFase("PRELIMINAR"));

        condicoes.CiclosNovos.Should().BeEmpty();
        condicoes.Prazos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O ciclo declarado como definitivo é recusado em ciclosNovos[i], depois do preliminar que ficou sem declarar")]
    public async Task DeclaradoComoDefinitivo_RecusaNoItemDoPedido()
    {
        CenarioDoCicloNovoNaConferencia cenario = ComPreliminarAberto();

        CondicoesConferidas condicoes = await cenario.ConferirAsync(DaFase("DEFINITIVO"));

        condicoes.CiclosNovos.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            (null, RetificacaoErrorCodes.CicloNovoNaoDeclarado),
            ("ciclosNovos[0]", RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto));
        condicoes.CiclosNovos[1].Error.Message.Should().Contain($"'{NomeDoTipoNaVersaoPublicada}'");
    }

    [Fact(DisplayName = "O item que não existe na versão publicada é recusado na posição do pedido, e o preliminar declarado depois dele vale")]
    public async Task ItemInexistente_RecusaNaPosicaoDoPedido()
    {
        CenarioDoCicloNovoNaConferencia cenario = ComPreliminarAberto();

        CondicoesConferidas condicoes = await cenario.ConferirAsync(new CicloNovoNoPedido("inexistente", null, TipoDoResultado, "PRELIMINAR"), DaFase("PRELIMINAR"));

        FieldError recusa = condicoes.CiclosNovos.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("ciclosNovos[0]");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto);
    }

    [Fact(DisplayName = "As recusas de prazo e as de ciclo novo saem separadas: o prazo no caminho da configuração e o ciclo novo no pedido")]
    public async Task PrazoAntecipado_ESemDeclarar_SaemSeparadas()
    {
        CenarioDoCicloNovoNaConferencia cenario = ComPreliminarAberto(diasAMaisNoTermino: -5);

        CondicoesConferidas condicoes = await cenario.ConferirAsync();

        condicoes.Prazos.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.TerminoDaInscricaoAntecipado);
        condicoes.CiclosNovos.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
    }

    [Fact(DisplayName = "Os atos do processo são lidos uma só vez, com ou sem ciclos declarados")]
    public async Task OsAtosSaoLidosUmaSoVez()
    {
        CenarioDoCicloNovoNaConferencia cenario = ComPreliminarAberto();

        await cenario.ConferirAsync(DaFase("PRELIMINAR"), DaFase("DEFINITIVO"));

        await cenario.Atos.Received(1).ListarDoProcessoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A fonte dos atos que não responde propaga a falha: não vira nenhum item publicado")]
    public async Task FonteDosAtosIndisponivel_PropagaAFalha()
    {
        CenarioDoCicloNovoNaConferencia cenario = ComPreliminarAberto();
        cenario.Atos.ListarDoProcessoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns<Task<IReadOnlyList<Unifesspa.UniPlus.Selecao.Domain.Entities.AtoDoProcesso>>>(
            _ => throw new InvalidOperationException("fonte indisponível"));

        Func<Task> conferir = () => cenario.ConferirAsync(DaFase("PRELIMINAR"));

        await conferir.Should().ThrowAsync<InvalidOperationException>().WithMessage("fonte indisponível");
    }

    [Fact(DisplayName = "A retificação que declara os ciclos grava os itens da versão base ordenados pela identidade, e a que não declara grava a lista vazia")]
    public void Origem_MontaOsCiclosNovosOrdenados()
    {
        CenarioDoCicloNovoNaConferencia cenario = ComPreliminarAberto();
        IdentidadeDoItemDoEdital preliminar = IdentidadeDoItemDoEdital.DaFase(cenario.FaseDaBase, cenario.Preliminar);
        IdentidadeDoItemDoEdital definitivo = IdentidadeDoItemDoEdital.DaFase(cenario.FaseDaBase, cenario.Definitivo);

        cenario.OrigemCom(DaFase("PRELIMINAR"), DaFase("DEFINITIVO")).Retificacao!.CiclosNovos.Should().Equal(
            new[] { preliminar, definitivo }.OrderBy(static item => item.Chave, StringComparer.Ordinal));
        cenario.OrigemCom().Retificacao!.CiclosNovos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O item declarado que não existe na versão base não entra nos ciclos novos gravados")]
    public void Origem_NaoGravaOItemInexistente()
    {
        CenarioDoCicloNovoNaConferencia cenario = ComPreliminarAberto();

        cenario.OrigemCom(new CicloNovoNoPedido("inexistente", null, TipoDoResultado, "PRELIMINAR")).Retificacao!.CiclosNovos.Should().BeEmpty();
    }
}
