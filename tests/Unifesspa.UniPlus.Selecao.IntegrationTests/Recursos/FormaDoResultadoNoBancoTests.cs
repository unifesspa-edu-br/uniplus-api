namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>O que o banco guarda do resultado, e o que a leitura aceita dele.</summary>
[Trait("Category", "Integration")]
public sealed class FormaDoResultadoNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Theory(DisplayName = "Em todo tipo de decisão, o resultado se grava cifrado e a leitura o devolve")]
    [InlineData(TipoMotivoDeDecisao.Classificacao, false)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, true)]
    public async Task Resultado_GravadoCifrado_LidoIgual(TipoMotivoDeDecisao tipo, bool melhora)
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync(tipo, Desfavoravel);
        await VotarContraEDecidirAsync(cenario, id, ["9.2.1", "Seção 3"]);

        JulgamentoDeRecurso lido = await cenario.LerAsync(id);

        ColunasCifradas(lido).Should().OnlyContain(static valor => valor != null);
        PropostaDoJulgamento proposta = lido.PropostaAtual!;
        VotacaoDoJulgamento votacao = proposta.Votacao!;
        (proposta.ItemMelhora, votacao.SentidoApurado, votacao.Favoraveis, votacao.Desfavoraveis)
            .Should().Be((melhora, Desfavoravel, 0, 2));
        proposta.Votos.Select(static voto => voto.Sentido).Should().Equal(Desfavoravel, Desfavoravel);
        (lido.Decisao!.Sentido, lido.Decisao.MotivoId).Should().Be((Desfavoravel, cenario.Motivo.Id));
        lido.Decisao.ItensDoEdital.Should().Equal("9.2.1", "Seção 3");
    }

    [Fact(DisplayName = "O voto favorável e o desfavorável cifrados ocupam o mesmo tamanho no banco")]
    public async Task VotosOpostos_TemOMesmoTamanho()
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync(TipoMotivoDeDecisao.AnaliseDocumental);
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Presidencia, Favoravel));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Integrante, Desfavoravel));

        IReadOnlyList<VotoDoJulgamento> votos = (await cenario.LerAsync(id)).PropostaAtual!.Votos;

        votos.Select(static voto => voto.Sentido).Should().BeEquivalentTo([Favoravel, Desfavoravel]);
        votos.Select(static voto => voto.ResultadoCifrado!.Length).Distinct().Should().ContainSingle();
    }

    [Fact]
    public async Task Votos_NoMesmoInstante_ListadosNaOrdemEmQueForamGravados()
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync(TipoMotivoDeDecisao.AnaliseDocumental);
        Guid primeiroId = Guid.Parse("ffffffff-ffff-7fff-bfff-ffffffffffff");
        Guid segundoId = Guid.Parse("00000000-0000-7000-8000-000000000001");
        await GravarVotoAsync(cenario, id, cenario.Presidencia, primeiroId, Favoravel);
        await GravarVotoAsync(cenario, id, cenario.Integrante, segundoId, Desfavoravel);

        IReadOnlyList<VotoDoJulgamento> votos = (await cenario.LerAsync(id)).PropostaAtual!.Votos;

        votos.Select(static voto => voto.Id).Should().Equal(primeiroId, segundoId);
        votos.Select(static voto => voto.RegistradoEm).Distinct().Should().ContainSingle();
        votos[0].OrdemDeRegistro.Should().BeLessThan(votos[1].OrdemDeRegistro);
    }

    [Fact(DisplayName = "O resultado cifrado copiado de outro voto é recusado na leitura")]
    public async Task ConteudoDeOutroVoto_FalhaNaLeitura()
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync(TipoMotivoDeDecisao.AnaliseDocumental);
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Integrante, Favoravel));
        Guid voto = (await cenario.LerAsync(id)).PropostaAtual!.Votos[0].Id;
        await cenario.ExecutarAsync($"""
            INSERT INTO selecao.votos_do_julgamento (id, proposta_id, lugar_id, numero_no_lugar, designacao_de_quem_votou_id, funcao_do_voto,
                deixou_o_lugar, resultado_cifrado, resultado_hmac, registrado_por_emissor, registrado_por_conta_id, registrado_em)
            SELECT '{Guid.CreateVersion7()}', proposta_id, lugar_id, 2, designacao_de_quem_votou_id, funcao_do_voto,
                deixou_o_lugar, resultado_cifrado, resultado_hmac, registrado_por_emissor, registrado_por_conta_id, registrado_em
            FROM selecao.votos_do_julgamento WHERE id = '{voto}';
            """);

        Func<Task> ler = () => cenario.LerAsync(id);

        (await ler.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("o vínculo não confere");
    }

    [Theory(DisplayName = "O banco recusa o voto gravado sem cifrar")]
    [InlineData(TipoMotivoDeDecisao.Classificacao)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental)]
    public async Task SemPrepararAGravacao_Recusado(TipoMotivoDeDecisao tipo)
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync(tipo);

        Func<Task> gravar = () => VotarSemPrepararAsync(cenario, id);

        ConstraintVioladaNaGravacao.NomeDaConstraintViolada((await gravar.Should().ThrowAsync<DbUpdateException>()).Which)
            .Should().Be("ck_votos_do_julgamento_resultado");
    }

    private async Task<(CenarioDoJulgamentoEmCurso Cenario, Guid JulgamentoId)> AbertoAsync(
        TipoMotivoDeDecisao tipo, SentidoDoMotivo sentidoDoMotivo = Favoravel)
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, tipo, sentidoDoMotivo);
        Guid id = await cenario.AbrirAsync();
        await cenario.PraticarAsync(id, cenario.Propor);
        return (cenario, id);
    }

    private static async Task VotarContraEDecidirAsync(CenarioDoJulgamentoEmCurso cenario, Guid id, IReadOnlyList<string> itensDoEdital)
    {
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Presidencia, Desfavoravel));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Integrante, Desfavoravel));
        await cenario.PraticarAsync(id, cenario.Encerrar);
        cenario.ItensDoEdital = itensDoEdital;
        await cenario.PraticarAsync(id, cenario.Decidir);
    }

    private static async Task VotarSemPrepararAsync(CenarioDoJulgamentoEmCurso cenario, Guid id)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentoDeRecurso julgamento = await cenario.ObterAsync(cenario.Repositorio(contexto), id);
        cenario.Votar(julgamento, cenario.Integrante, Desfavoravel);
        await contexto.SaveChangesAsync();
    }

    private static async Task GravarVotoAsync(CenarioDoJulgamentoEmCurso cenario, Guid id, DesignacaoNaBanca pessoa, Guid votoId, SentidoDoMotivo sentido)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentosDeRecursoRepository repositorio = cenario.Repositorio(contexto);
        JulgamentoDeRecurso julgamento = await cenario.ObterAsync(repositorio, id);
        cenario.Votar(julgamento, pessoa, sentido);
        VotoDoJulgamento voto = julgamento.PropostaAtual!.Votos.Single(voto => voto.OrdemDeRegistro == 0);
        contexto.Entry(voto).Property(static voto => voto.Id).CurrentValue = votoId;
        await repositorio.PrepararGravacaoAsync(julgamento);
        await contexto.SaveChangesAsync();
    }

    private static byte[]?[] ColunasCifradas(JulgamentoDeRecurso julgamento)
    {
        PropostaDoJulgamento proposta = julgamento.PropostaAtual!;
        return [proposta.ResultadoCifrado, proposta.Votos[0].ResultadoCifrado, proposta.Votacao!.ResultadoCifrado, julgamento.Decisao!.ResultadoCifrado];
    }
}
