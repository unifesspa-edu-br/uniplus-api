namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

public sealed class JulgamentosDoDefinitivoDaClassificacaoTests
{
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();

    [Fact]
    public async Task ListarAsync_DefinitivoComCalculo_UsaPrazosDeTodosOsCiclos()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(new DateOnly(2027, 12, 31));
        AtoDoProcesso primeiro = _cenario.Publicado(Materia, preliminar.Id);
        PrazoDeRecurso prazo1 = _cenario.Recursos.ComPrazo(primeiro, Agora);
        PrazoDeRecurso prazo2 = _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id, 2, primeiro), Agora);
        (Guid InscricaoId, Guid JulgamentoId, Guid? ChamadaId)[] pares = [(Guid.NewGuid(), Guid.NewGuid(), null), (Guid.NewGuid(), Guid.NewGuid(), null)];
        _cenario.JulgamentosDoDefinitivo.ListarDecididosDosPrazosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(pares);
        (AtoAPublicar ato, ItemDeclaradoPelaVersaoVigente item) = await Preparar(definitivo);

        IReadOnlyList<JulgamentoComposto> compostos = await Servico().ListarAsync(ComCalculo(ato, definitivo), item, CancellationToken.None);

        compostos.Should().Equal(pares.Select(static par => new JulgamentoComposto(par.InscricaoId, par.JulgamentoId)));
        await _cenario.JulgamentosDoDefinitivo.Received(1).ListarDecididosDosPrazosAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2 && ids.Contains(prazo1.Id) && ids.Contains(prazo2.Id)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListarAsync_DefinitivoSemCalculo_NaoConsultaJulgamentos()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();
        _cenario.Publicado(Materia, preliminar.Id);
        (AtoAPublicar ato, ItemDeclaradoPelaVersaoVigente item) = await Preparar(definitivo);

        (await Servico().ListarAsync(ato, item, CancellationToken.None)).Should().BeEmpty();
        await _cenario.JulgamentosDoDefinitivo.DidNotReceiveWithAnyArgs().ListarDecididosDosPrazosAsync(default!, default);
    }

    [Fact]
    public async Task PublicarAsync_ComJulgamentosCompostos_GravaOsPares()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();
        _cenario.Publicado(Materia, preliminar.Id);
        (AtoAPublicar ato, _) = await Preparar(definitivo);
        JulgamentoComposto julgamento = new(Guid.NewGuid(), Guid.NewGuid());

        (await _cenario.Publicacao().PublicarAsync(ato with { JulgamentosCompostos = [julgamento] }, CancellationToken.None)).Resposta.IsSuccess.Should().BeTrue();
        _cenario.JulgamentosDoDefinitivo.Received(1).AdicionarVarios(Arg.Is<IReadOnlyCollection<JulgamentoDoDefinitivo>>(
            registros => registros.Count == 1 && registros.Single().InscricaoId == julgamento.InscricaoId && registros.Single().JulgamentoId == julgamento.JulgamentoId));
    }

    [Fact]
    public async Task PrepararAsync_PublicacaoRecusada_NaoConsultaJulgamentos()
    {
        (_, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();

        (await _cenario.Preparacao().PrepararAsync(_cenario.Comando(definitivo.Id), _cenario.FaseDoItem.FaseId, CancellationToken.None)).IsFailure.Should().BeTrue();
        await _cenario.JulgamentosDoDefinitivo.DidNotReceiveWithAnyArgs().ListarDecididosDosPrazosAsync(default!, default);
    }

    [Fact]
    public async Task PublicarAsync_DefinitivoSemCalculo_NaoGravaJulgamentos()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();
        _cenario.Publicado(Materia, preliminar.Id);

        (await _cenario.Publicar(_cenario.Comando(definitivo.Id))).Resposta.IsSuccess.Should().BeTrue();
        _cenario.JulgamentosDoDefinitivo.DidNotReceiveWithAnyArgs().AdicionarVarios(default!);
    }

    [Fact]
    public async Task PublicarAsync_CorrecaoDoDefinitivo_NaoGravaJulgamentos()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();
        _cenario.Publicado(Materia, preliminar.Id);
        AtoDoProcesso publicado = _cenario.Publicado(Materia, definitivo.Id);

        (await _cenario.Publicar(_cenario.Comando(definitivo.Id, corrige: publicado.Id))).Resposta.IsSuccess.Should().BeTrue();
        _cenario.JulgamentosDoDefinitivo.DidNotReceiveWithAnyArgs().AdicionarVarios(default!);
    }

    [Fact]
    public async Task PublicarAsync_Preliminar_NaoGravaJulgamentos()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();

        (await _cenario.Publicar(_cenario.Comando(preliminar.Id))).Resposta.IsSuccess.Should().BeTrue();
        _cenario.JulgamentosDoDefinitivo.DidNotReceiveWithAnyArgs().AdicionarVarios(default!);
    }

    [Fact]
    public async Task ListarAsync_ChamadaDiferenteDaEsperada_LancaExcecaoNasDuasEntradas()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();
        _cenario.Publicado(Materia, preliminar.Id);
        (AtoAPublicar ato, ItemDeclaradoPelaVersaoVigente item) = await Preparar(definitivo);
        Guid chamada = Guid.NewGuid();
        _cenario.JulgamentosDoDefinitivo.ListarDecididosDosPrazosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([(Guid.NewGuid(), Guid.NewGuid(), chamada)]);
        Func<Task> classificacao = async () => await Servico().ListarAsync(ComCalculo(ato, definitivo), item, CancellationToken.None);
        Func<Task> daChamada = async () => await Servico().ListarAsync(_cenario.ProcessoId, [], Guid.NewGuid(), CancellationToken.None);
        await classificacao.Should().ThrowAsync<InvalidOperationException>().WithMessage("*chamada*esperada*");
        await daChamada.Should().ThrowAsync<InvalidOperationException>().WithMessage("*chamada*esperada*");
    }

    private JulgamentosDosRecursosDosPreliminares Servico() => new(_cenario.Prazos, _cenario.JulgamentosDoDefinitivo);

    private AtoAPublicar ComCalculo(AtoAPublicar ato, ProdutoDaFase produto) => ato with
    {
        Calculo = new(Guid.NewGuid(), OcorrenciaDoItemDoEdital.Criar(_cenario.ProcessoId, _cenario.ItensDoCronograma[produto.Id].Chave, 1)),
    };

    private async Task<(AtoAPublicar, ItemDeclaradoPelaVersaoVigente)> Preparar(ProdutoDaFase definitivo)
    {
        AtoAPublicar ato = (await _cenario.Preparacao().PrepararAsync(_cenario.Comando(definitivo.Id), _cenario.FaseDoItem.FaseId, CancellationToken.None)).Value
            ?? throw new InvalidOperationException("A publicação não foi preparada.");
        ConfiguracaoVigente vigente = (await new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs)
            .LerAsync(_cenario.ProcessoId, Agora, CancellationToken.None)).Value ?? throw new InvalidOperationException("A configuração não foi lida.");
        ProjecaoDosProdutosPrevistos.Declarado declarado = ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Configuracao, definitivo.Id)
            ?? throw new InvalidOperationException("O item não foi declarado.");
        CiclosDosItensDoEdital ciclos = new(CadeiasDosProdutosPrevistos.De(_cenario.AtosDoProcesso), []);
        return (ato, new(vigente, declarado, ciclos));
    }
}
