namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>O que o banco guarda do resultado, e o que a leitura aceita dele.</summary>
[Trait("Category", "Integration")]
public sealed class FormaDoResultadoNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Theory(DisplayName = "As sete colunas do resultado estão em claro na classificação, e só as quatro cifradas, na análise documental")]
    [InlineData(TipoMotivoDeDecisao.Classificacao, 7, 0)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, 0, 4)]
    public async Task Resultado_EmUmaSoForma(TipoMotivoDeDecisao tipo, int emClaro, int cifradas)
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync(tipo);
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Presidencia, Favoravel));
        await cenario.PraticarAsync(id, julgamento => cenario.Votar(julgamento, cenario.Integrante, Favoravel));
        await cenario.PraticarAsync(id, cenario.Encerrar);
        await cenario.PraticarAsync(id, cenario.Decidir);

        JulgamentoDeRecurso lido = await cenario.LerAsync(id);

        ColunasEmClaro(lido).Count(static valor => valor is not null).Should().Be(emClaro);
        ColunasCifradas(lido).Count(static valor => valor is not null).Should().Be(cifradas);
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

    [Theory(DisplayName = "O banco recusa o voto gravado sem preparar a forma dele")]
    [InlineData(TipoMotivoDeDecisao.Classificacao)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental)]
    public async Task SemPrepararAGravacao_Recusado(TipoMotivoDeDecisao tipo)
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync(tipo);

        Func<Task> gravar = () => VotarSemPrepararAsync(cenario, id);

        ConstraintVioladaNaGravacao.NomeDaConstraintViolada((await gravar.Should().ThrowAsync<DbUpdateException>()).Which)
            .Should().Be("ck_votos_do_julgamento_resultado");
    }

    [Fact(DisplayName = "O voto em claro continua legível onde hoje se cifra")]
    public async Task VotoEmClaro_LidoOndeSeCifra()
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync(TipoMotivoDeDecisao.AnaliseDocumental);

        await cenario.IncluirVotoDoIntegranteAsync(Guid.CreateVersion7(), await PropostaAsync(cenario, id), "'DESFAVORAVEL', NULL, NULL");

        VotoDoJulgamento lido = (await cenario.LerAsync(id)).PropostaAtual!.Votos.Should().ContainSingle().Subject;
        (lido.Sentido, lido.SentidoEmClaro, lido.ResultadoCifrado).Should().Be((Desfavoravel, Desfavoravel, null));
    }

    [Fact(DisplayName = "O voto cifrado continua legível onde hoje se grava em claro")]
    public async Task VotoCifrado_LidoOndeSeGravaEmClaro()
    {
        (CenarioDoJulgamentoEmCurso cenario, Guid id) = await AbertoAsync(TipoMotivoDeDecisao.Classificacao);

        Guid voto = Guid.CreateVersion7();
        ConteudoCifradoDoRegistro cifrado = await new CifraPresaAoRegistro(fixture.Encryption, fixture.BlindIndex, "voto_do_julgamento")
            .CifrarAsync(voto, [(byte)Desfavoravel], CancellationToken.None);

        await cenario.IncluirVotoDoIntegranteAsync(voto, await PropostaAsync(cenario, id),
            $"NULL, decode('{Convert.ToHexString(cifrado.Cifrado)}', 'hex'), decode('{Convert.ToHexString(cifrado.Hmac)}', 'hex')");

        VotoDoJulgamento lido = (await cenario.LerAsync(id)).PropostaAtual!.Votos.Should().ContainSingle().Subject;
        (lido.Sentido, lido.SentidoEmClaro).Should().Be((Desfavoravel, null));
    }

    private async Task<(CenarioDoJulgamentoEmCurso Cenario, Guid JulgamentoId)> AbertoAsync(TipoMotivoDeDecisao tipo)
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, tipo);
        Guid id = await cenario.AbrirAsync();
        await cenario.PraticarAsync(id, julgamento => cenario.Propor(julgamento, itemMelhora: true));
        return (cenario, id);
    }

    private static async Task<Guid> PropostaAsync(CenarioDoJulgamentoEmCurso cenario, Guid id) => (await cenario.LerAsync(id)).PropostaAtual!.Id;

    private static async Task VotarSemPrepararAsync(CenarioDoJulgamentoEmCurso cenario, Guid id)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        JulgamentoDeRecurso julgamento = await cenario.ObterAsync(cenario.Repositorio(contexto), id);
        cenario.Votar(julgamento, cenario.Integrante, Desfavoravel);
        await contexto.SaveChangesAsync();
    }

    private static object?[] ColunasEmClaro(JulgamentoDeRecurso julgamento)
    {
        PropostaDoJulgamento proposta = julgamento.PropostaAtual!;
        VotacaoDoJulgamento votacao = proposta.Votacao!;
        return
        [
            proposta.ItemMelhoraEmClaro, proposta.Votos[0].SentidoEmClaro,
            votacao.SentidoApuradoEmClaro, votacao.FavoraveisEmClaro, votacao.DesfavoraveisEmClaro,
            julgamento.Decisao!.SentidoEmClaro, julgamento.Decisao.MotivoIdEmClaro,
        ];
    }

    private static byte[]?[] ColunasCifradas(JulgamentoDeRecurso julgamento)
    {
        PropostaDoJulgamento proposta = julgamento.PropostaAtual!;
        return [proposta.ResultadoCifrado, proposta.Votos[0].ResultadoCifrado, proposta.Votacao!.ResultadoCifrado, julgamento.Decisao!.ResultadoCifrado];
    }
}
