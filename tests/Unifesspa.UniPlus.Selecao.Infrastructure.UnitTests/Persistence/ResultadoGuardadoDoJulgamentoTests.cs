namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>O que revela o resultado do julgamento se grava na forma que ele exige e volta igual, sem que o tamanho o revele.</summary>
public sealed class ResultadoGuardadoDoJulgamentoTests
{
    private static readonly Guid Motivo = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");

    [Fact(DisplayName = "Fora da classificação, o resultado só existe cifrado, com os bytes na ordem que o banco já guarda")]
    public async Task AnaliseDocumental_GuardaCifrado()
    {
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.AnaliseDocumental, motivoId: Motivo);

        (await ConteudosAsync(teste)).Should().Equal("01", "01", "010000000200000001", "0100112233445566778899AABBCCDDEEFF");
        teste.Proposta.ItemMelhoraEmClaro.Should().BeNull();
        teste.Proposta.Votos[0].SentidoEmClaro.Should().BeNull();
        VotacaoDoJulgamento votacao = teste.Proposta.Votacao!;
        (votacao.SentidoApuradoEmClaro, votacao.FavoraveisEmClaro, votacao.DesfavoraveisEmClaro).Should().Be((null, null, null));
        (teste.Julgamento.Decisao!.SentidoEmClaro, teste.Julgamento.Decisao.MotivoIdEmClaro).Should().Be((null, null));
    }

    [Fact(DisplayName = "Na classificação, o resultado fica em claro e nada se cifra")]
    public async Task Classificacao_GuardaEmClaro()
    {
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.Classificacao, motivoId: Motivo);

        Cifrados(teste.Julgamento).Should().HaveCount(4).And.OnlyContain(static cifrado => cifrado == null);
        teste.Proposta.ItemMelhoraEmClaro.Should().BeTrue();
        teste.Proposta.Votos[0].SentidoEmClaro.Should().Be(Favoravel);
        VotacaoDoJulgamento votacao = teste.Proposta.Votacao!;
        (votacao.SentidoApuradoEmClaro, votacao.FavoraveisEmClaro, votacao.DesfavoraveisEmClaro).Should().Be((Favoravel, 2, 1));
        (teste.Julgamento.Decisao!.SentidoEmClaro, teste.Julgamento.Decisao.MotivoIdEmClaro).Should().Be((Favoravel, Motivo));
    }

    [Fact(DisplayName = "O resultado favorável e o desfavorável cifrados têm o mesmo tamanho")]
    public async Task FavoravelEDesfavoravel_TemOMesmoTamanho()
    {
        using JulgamentoSemBanco favoravel = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.Heteroidentificacao, Favoravel);
        using JulgamentoSemBanco desfavoravel = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.Heteroidentificacao, Desfavoravel);

        Cifrados(favoravel.Julgamento).Select(static cifrado => cifrado!.Length)
            .Should().Equal(Cifrados(desfavoravel.Julgamento).Select(static cifrado => cifrado!.Length));
    }

    [Theory(DisplayName = "O resultado lido das colunas é o que foi gravado, nas duas formas e nos dois sentidos")]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, Favoravel)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, Desfavoravel)]
    [InlineData(TipoMotivoDeDecisao.Classificacao, Favoravel)]
    [InlineData(TipoMotivoDeDecisao.Classificacao, Desfavoravel)]
    public async Task Restaurar_DevolveOQueFoiGravado(TipoMotivoDeDecisao tipo, Domain.Enums.SentidoDoMotivo sentido)
    {
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(tipo, sentido, Motivo);
        using UniPlusDbContext outroContexto = ModeloDaSelecao.ContextoSemBanco();

        JulgamentoDeRecurso lido = teste.Reler(outroContexto);
        await RestaurarAsync(teste, lido);

        PropostaDoJulgamento proposta = lido.PropostaAtual!;
        proposta.ItemMelhora.Should().Be(sentido == Favoravel);
        proposta.Votos.Should().ContainSingle().Which.Sentido.Should().Be(sentido);
        (proposta.Votacao!.SentidoApurado, proposta.Votacao.Favoraveis, proposta.Votacao.Desfavoraveis).Should().Be((sentido, 2, 1));
        (lido.Decisao!.Sentido, lido.Decisao.MotivoId).Should().Be((sentido, Motivo));
        outroContexto.ChangeTracker.HasChanges().Should().BeFalse("decifrar não altera nenhuma coluna");
    }

    [Fact(DisplayName = "O resultado cifrado que não foi decifrado não se lê")]
    public async Task SemRestaurar_Lanca()
    {
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.AnaliseDocumental);
        using UniPlusDbContext outroContexto = ModeloDaSelecao.ContextoSemBanco();

        JulgamentoDeRecurso lido = teste.Reler(outroContexto);

        FluentActions.Invoking(() => lido.Decisao!.Sentido).Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "O conteúdo cifrado de outro voto é recusado na leitura")]
    public async Task ConteudoDeOutroVoto_Recusado()
    {
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.AnaliseDocumental);
        using JulgamentoSemBanco outro = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.AnaliseDocumental);
        using UniPlusDbContext outroContexto = ModeloDaSelecao.ContextoSemBanco();
        VotoDoJulgamento origem = outro.Proposta.Votos[0];

        JulgamentoDeRecurso lido = teste.Reler(outroContexto, colunas =>
            (colunas[nameof(origem.ResultadoCifrado)], colunas[nameof(origem.ResultadoHmac)]) = (origem.ResultadoCifrado, origem.ResultadoHmac));
        Func<Task> restaurar = () => RestaurarAsync(teste, lido);

        (await restaurar.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("o vínculo não confere");
    }

    [Theory(DisplayName = "O registro de quem deixou o lugar não tem resultado em nenhuma forma")]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental)]
    [InlineData(TipoMotivoDeDecisao.Classificacao)]
    public async Task QuemDeixouOLugar_NaoTemResultado(TipoMotivoDeDecisao tipo)
    {
        using JulgamentoSemBanco teste = new(tipo);
        await teste.Repositorio.AdicionarAsync(teste.Julgamento);
        VotoDoJulgamento deixado = teste.Votar(sentido: null, numeroNoLugar: 2);

        await teste.Repositorio.PrepararGravacaoAsync(teste.Julgamento);

        (deixado.SentidoEmClaro, deixado.ResultadoCifrado, deixado.ResultadoHmac).Should().Be((null, null, null));
        teste.Contexto.Entry(deixado).State.Should().Be(EntityState.Added);
    }

    private static Task RestaurarAsync(JulgamentoSemBanco teste, JulgamentoDeRecurso lido) =>
        new ResultadoGuardadoDoJulgamento(teste.Cifra, teste.Indice).RestaurarAsync(lido, CancellationToken.None);

    private static byte[]?[] Cifrados(JulgamentoDeRecurso julgamento)
    {
        PropostaDoJulgamento proposta = julgamento.PropostaAtual!;
        return [proposta.ResultadoCifrado, proposta.Votos[0].ResultadoCifrado, proposta.Votacao!.ResultadoCifrado, julgamento.Decisao!.ResultadoCifrado];
    }

    private static async Task<IReadOnlyList<string>> ConteudosAsync(JulgamentoSemBanco teste)
    {
        List<string> conteudos = [];
        foreach (byte[]? cifrado in Cifrados(teste.Julgamento))
        {
            conteudos.Add(Convert.ToHexString(await teste.Cifra.DecryptAsync("uniplus-selecao-sensiveis-aesgcm", cifrado!)));
        }

        return conteudos;
    }
}
