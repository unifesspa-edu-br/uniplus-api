namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A leitura dos dados do documento pelos repositórios reais, a partir de um cálculo gravado com os pareceres.</summary>
[Trait("Category", "Integration")]
public sealed class LeituraDosDadosDoDocumentoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private static readonly DateTimeOffset Instante = CenarioDeDesignacaoParaAutorizacao.Inicio.AddHours(1);

    [Fact(DisplayName = "Traz o número, o motivo da versão publicada e os itens do edital de quem foi eliminado em todos os cursos")]
    public async Task Ler_CalculoComPareceres_TrazOsDadosDoDocumento()
    {
        await using CenarioDoParecerSobreOCalculo cenario = await CenarioDoParecerSobreOCalculo.CriarAsync(fixture.CreateDbContext);
        (CalculoDaClassificacao calculo, Guid[] inscricoes) = await CalcularComPareceresAsync(cenario);

        DadosLidosDoDocumento lidos = await LerAsync(cenario, calculo);

        lidos.Dados.Calculo.Should().BeEquivalentTo(calculo);
        lidos.Dados.Inscricoes.ToDictionary(static inscricao => inscricao.InscricaoId, static inscricao => inscricao.NumeroInscricao)
            .Should().BeEquivalentTo(await NumerosAsync(cenario.Contexto, inscricoes));
        InscricaoNoDocumento eliminada = lidos.Dados.Inscricoes.Should().ContainSingle(static inscricao => inscricao.Motivo != null).Which;
        eliminada.InscricaoId.Should().Be(inscricoes[CenarioDoParecerSobreOCalculo.Eliminada]);
        eliminada.Motivo!.Motivo.Should().Be("Condições do edital conferidas pela banca");
        eliminada.Motivo.ItensDescumpridos.Should().Equal("Item 5.2", "Item 5.1");
        (lidos.Resultado.Papel, lidos.CasasDaNota).Should().Be((PapelDaPublicacaoPrevista.Preliminar, 2));
    }

    [Fact(DisplayName = "O resumo se repete enquanto os dados não mudam e muda com um parecer substituído")]
    public async Task Ler_ParecerSubstituido_MudaOResumo()
    {
        await using CenarioDoParecerSobreOCalculo cenario = await CenarioDoParecerSobreOCalculo.CriarAsync(fixture.CreateDbContext);
        (CalculoDaClassificacao calculo, Guid[] inscricoes) = await CalcularComPareceresAsync(cenario);
        string original = (await LerAsync(cenario, calculo)).ResumoSemAssinantes;
        (await LerAsync(cenario, calculo)).ResumoSemAssinantes.Should().Be(original);
        ParecerDaClassificacao primeiro = (await cenario.LerPareceresAsync()).Single(parecer => parecer.InscricaoId == inscricoes[0]);

        await cenario.DarParecerAsync(calculo, inscricoes[0], Instante.AddHours(1), substituiId: primeiro.Id);

        (await LerAsync(cenario, calculo)).ResumoSemAssinantes.Should().NotBe(original);
    }

    private static async Task<(CalculoDaClassificacao Calculo, Guid[] Inscricoes)> CalcularComPareceresAsync(CenarioDoParecerSobreOCalculo cenario)
    {
        Guid[] inscricoes = await cenario.InscreverAsync(ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);
        CalculoDaClassificacao calculo = await cenario.CalcularAsync(inscricoes);
        foreach (Guid inscricao in inscricoes)
        {
            await cenario.DarParecerAsync(calculo, inscricao, Instante,
                itens: inscricao == inscricoes[CenarioDoParecerSobreOCalculo.Eliminada] ? ["Item 5.2", "Item 5.1"] : null);
        }

        return (calculo, inscricoes);
    }

    private async Task<DadosLidosDoDocumento> LerAsync(CenarioDoParecerSobreOCalculo cenario, CalculoDaClassificacao calculo)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        LeituraDosDadosDoDocumento leitura = new(
            new LeitorDoCalculoInteiro(contexto), new(ProcessoSeletivoRepositoryDeTeste.Criar(contexto), new EnvelopeCodec()),
            new PareceresDaClassificacaoRepository(contexto), new(new MotivoDeDecisaoDoProcessoRepository(contexto)),
            RepositoriosDaInscricaoDeTeste.Inscricoes(contexto, fixture),
            new NomesDasInscricoes(contexto, new ValorGravadoDaResposta(fixture.Encryption, new())),
            new(new(new(new AtoDoProcessoRepository(contexto), new(ProcessoSeletivoRepositoryDeTeste.Criar(contexto), new EnvelopeCodec()))),
                new PublicacoesDoCalculoRepository(contexto), new LeitorDoCalculoDasInscricoes(contexto),
                new(ProcessoSeletivoRepositoryDeTeste.Criar(contexto), new EnvelopeCodec()),
                new PareceresDaClassificacaoRepository(contexto), new(new MotivoDeDecisaoDoProcessoRepository(contexto))));
        OcorrenciaDoItemDoEdital item = OcorrenciaDoItemDoEdital.Criar(cenario.ProcessoId, cenario.Item, calculo.CicloDoItem);
        return (await leitura.LerAsync(item, calculo, CancellationToken.None)).Value!;
    }

    private static Task<Dictionary<Guid, string>> NumerosAsync(UniPlusDbContext contexto, Guid[] inscricoes) => contexto.Inscricoes.AsNoTracking()
        .Where(inscricao => inscricoes.Contains(inscricao.Id)).ToDictionaryAsync(static inscricao => inscricao.Id, static inscricao => inscricao.NumeroInscricao!);
}
