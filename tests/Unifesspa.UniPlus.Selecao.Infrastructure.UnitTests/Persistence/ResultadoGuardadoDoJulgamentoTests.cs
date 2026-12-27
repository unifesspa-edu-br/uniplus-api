namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>O que revela o resultado do julgamento se grava cifrado e volta igual, sem que o tamanho o revele.</summary>
public sealed class ResultadoGuardadoDoJulgamentoTests
{
    private static readonly Guid Motivo = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");
    private static readonly Guid Ato = Guid.Parse("ffeeddcc-bbaa-9988-7766-554433221100");

    public static TheoryData<TipoMotivoDeDecisao> TiposDeDecisao => [.. Enum.GetValues<TipoMotivoDeDecisao>()];

    [Theory(DisplayName = "Em todo tipo de decisão, a proposta, o voto, a votação e a decisão se gravam cifrados")]
    [MemberData(nameof(TiposDeDecisao))]
    public async Task TodoTipoDeDecisao_GuardaCifrado(TipoMotivoDeDecisao tipo)
    {
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(tipo, motivoId: Motivo);

        Cifrados(teste.Julgamento).Should().HaveCount(4).And.OnlyContain(static cifrado => cifrado != null);
    }

    [Fact(DisplayName = "O conteúdo cifrado tem os bytes na ordem que o banco já guarda")]
    public async Task ConteudoCifrado_TemOsBytesNaOrdemGravada()
    {
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.AnaliseDocumental, motivoId: Motivo);

        (await ConteudosAsync(teste)).Should().Equal("01", "01", "010000000200000001",
            "0100112233445566778899AABBCCDDEEFF00000000000000000000000000000000");
    }

    [Fact(DisplayName = "O resultado favorável e o desfavorável cifrados têm o mesmo tamanho")]
    public async Task FavoravelEDesfavoravel_TemOMesmoTamanho()
    {
        using JulgamentoSemBanco favoravel = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.GabaritoDaProva, Favoravel);
        using JulgamentoSemBanco desfavoravel = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.GabaritoDaProva, Desfavoravel);

        Cifrados(favoravel.Julgamento).Select(static cifrado => cifrado!.Length)
            .Should().Equal(Cifrados(desfavoravel.Julgamento).Select(static cifrado => cifrado!.Length));
    }

    [Fact(DisplayName = "A decisão favorável, a desfavorável e a que registra o ato que atendeu o pedido têm o mesmo tamanho")]
    public async Task Decisao_TemOMesmoTamanhoComESemAto()
    {
        using JulgamentoSemBanco favoravel = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.AnaliseDocumental, Favoravel);
        using JulgamentoSemBanco desfavoravel = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.AnaliseDocumental, Desfavoravel);
        using JulgamentoSemBanco atendida = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.AnaliseDocumental, atoQueAtendeuId: Ato);

        int[] tamanhos = [.. new[] { favoravel, desfavoravel, atendida }.Select(static teste => teste.Julgamento.Decisao!.ResultadoCifrado!.Length)];

        tamanhos.Distinct().Should().ContainSingle();
        (await ConteudosAsync(atendida))[3].Should().EndWith("FFEEDDCCBBAA99887766554433221100");
    }

    [Theory(DisplayName = "O ato que atendeu o pedido volta como foi gravado, e a decisão sem ele volta sem nenhum")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Restaurar_DevolveOAtoQueAtendeu(bool atendida)
    {
        Guid? ato = atendida ? Ato : null;
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(
            TipoMotivoDeDecisao.AnaliseDocumental, motivoId: Motivo, atoQueAtendeuId: ato);
        using UniPlusDbContext outroContexto = ModeloDaSelecao.ContextoSemBanco();

        JulgamentoDeRecurso lido = teste.Reler(outroContexto);
        await RestaurarAsync(teste, lido);

        (lido.Decisao!.Sentido, lido.Decisao.MotivoId, lido.Decisao.AtoQueAtendeuId).Should().Be((Favoravel, Motivo, ato));
    }

    [Theory(DisplayName = "O resultado decifrado é o que foi gravado, nos dois sentidos")]
    [InlineData(TipoMotivoDeDecisao.GabaritoDaProva, Favoravel)]
    [InlineData(TipoMotivoDeDecisao.GabaritoDaProva, Desfavoravel)]
    [InlineData(TipoMotivoDeDecisao.Classificacao, Favoravel)]
    [InlineData(TipoMotivoDeDecisao.Classificacao, Desfavoravel)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, Favoravel)]
    public async Task Restaurar_DevolveOQueFoiGravado(TipoMotivoDeDecisao tipo, Domain.Enums.SentidoDoMotivo sentido)
    {
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(tipo, sentido, Motivo);
        using UniPlusDbContext outroContexto = ModeloDaSelecao.ContextoSemBanco();

        JulgamentoDeRecurso lido = teste.Reler(outroContexto);
        await RestaurarAsync(teste, lido);

        PropostaDoJulgamento proposta = lido.PropostaAtual!;
        proposta.ItemMelhora.Should().Be(tipo == TipoMotivoDeDecisao.AnaliseDocumental);
        proposta.Votos.Should().ContainSingle().Which.Sentido.Should().Be(sentido);
        (proposta.Votacao!.SentidoApurado, proposta.Votacao.Favoraveis, proposta.Votacao.Desfavoraveis).Should().Be((sentido, 2, 1));
        (lido.Decisao!.Sentido, lido.Decisao.MotivoId).Should().Be((sentido, Motivo));
        outroContexto.ChangeTracker.HasChanges().Should().BeFalse("decifrar não altera nenhuma coluna");
    }

    [Fact(DisplayName = "Vários votos decifrados ao mesmo tempo voltam cada um com o próprio sentido")]
    public async Task Restaurar_VariosVotos_CadaUmComOProprioSentido()
    {
        using JulgamentoSemBanco teste = new(TipoMotivoDeDecisao.AnaliseDocumental);
        await teste.Repositorio.AdicionarAsync(teste.Julgamento);
        Dictionary<Guid, Domain.Enums.SentidoDoMotivo> dados = Enumerable.Range(0, 40)
            .Select(static posicao => posicao % 3 == 0 ? Favoravel : Desfavoravel)
            .ToDictionary(sentido => teste.Votar(sentido).Id, static sentido => sentido);
        await teste.Repositorio.PrepararGravacaoAsync(teste.Julgamento);
        using UniPlusDbContext outroContexto = ModeloDaSelecao.ContextoSemBanco();

        JulgamentoDeRecurso lido = teste.Reler(outroContexto);
        await RestaurarAsync(teste, lido);

        lido.PropostaAtual!.Votos.ToDictionary(static voto => voto.Id, static voto => voto.Sentido!.Value).Should().BeEquivalentTo(dados);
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

    [Fact(DisplayName = "O registro de quem deixou o lugar não tem resultado")]
    public async Task QuemDeixouOLugar_NaoTemResultado()
    {
        using JulgamentoSemBanco teste = new(TipoMotivoDeDecisao.AnaliseDocumental);
        await teste.Repositorio.AdicionarAsync(teste.Julgamento);
        VotoDoJulgamento deixado = teste.Votar(sentido: null, numeroNoLugar: 2);

        await teste.Repositorio.PrepararGravacaoAsync(teste.Julgamento);

        (deixado.ResultadoCifrado, deixado.ResultadoHmac).Should().Be((null, null));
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
