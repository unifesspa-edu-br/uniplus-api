namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed class DecisoesDaHomologacaoRepositoryTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ObterVigentesAsync_CadeiasEOcorrencias_RetornaUltimasDaOcorrencia()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (Guid primeira, Guid segunda, Guid ultima, Guid outra) = await PrepararAsync(cenario);
        DecisoesDaHomologacaoRepository repositorio = new(cenario.Contexto);
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(cenario.ProcessoId, "item", 1);
        cenario.Contexto.ChangeTracker.Clear();
        Guid[] ids = [primeira, segunda, .. Enumerable.Range(0, 998).Select(_ => Guid.NewGuid())];
        IReadOnlyDictionary<Guid, DecisaoVigenteDaInscricao> vigentes = await repositorio.ObterVigentesAsync(ocorrencia, ids);
        vigentes.Should().HaveCount(2);
        vigentes[primeira].Id.Should().Be(ultima);
        vigentes[segunda].Id.Should().Be(outra);
    }

    private static async Task<(Guid Primeira, Guid Segunda, Guid Ultima, Guid Outra)> PrepararAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        InscricaoRecord primeira = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        InscricaoRecord segunda = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo(),
            "MOTIVO_TESTE", "Motivo fictício", null, SentidoDoMotivo.Desfavoravel)).Value!;
        cenario.Contexto.AddRange(primeira, segunda, motivo);
        await cenario.Contexto.SaveChangesAsync();
        (Guid ultima, Guid outra) = await RegistrarDecisoesAsync(cenario, primeira.Id, segunda.Id, motivo.Id);
        return (primeira.Id, segunda.Id, ultima, outra);
    }

    private static async Task<(Guid Ultima, Guid Outra)> RegistrarDecisoesAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid primeira, Guid segunda, Guid motivo)
    {
        DecisoesDaHomologacaoRepository repositorio = new(cenario.Contexto);
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(cenario.ProcessoId, "item", 1);
        DecisaoDaHomologacaoDaInscricao inicial = Criar(cenario, ocorrencia, primeira, motivo, null);
        repositorio.Adicionar(inicial);
        await cenario.Contexto.SaveChangesAsync();
        DecisaoDaHomologacaoDaInscricao seguinte = Criar(cenario, ocorrencia, primeira, motivo, inicial.Id);
        repositorio.Adicionar(seguinte);
        await cenario.Contexto.SaveChangesAsync();
        return await RegistrarFinaisAsync(cenario, primeira, segunda, motivo, seguinte.Id);
    }

    private static async Task<(Guid Ultima, Guid Outra)> RegistrarFinaisAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid primeira, Guid segunda, Guid motivo, Guid anterior)
    {
        DecisoesDaHomologacaoRepository repositorio = new(cenario.Contexto);
        DecisaoDaHomologacaoDaInscricao ultima = Criar(cenario, OcorrenciaDoItemDoEdital.Criar(cenario.ProcessoId, "item", 1), primeira, motivo, anterior);
        DecisaoDaHomologacaoDaInscricao outra = Criar(cenario, OcorrenciaDoItemDoEdital.Criar(cenario.ProcessoId, "item", 1), segunda, motivo, null);
        repositorio.Adicionar(ultima);
        repositorio.Adicionar(outra);
        repositorio.Adicionar(Criar(cenario, OcorrenciaDoItemDoEdital.Criar(cenario.ProcessoId, "outro", 1), primeira, motivo, null));
        repositorio.Adicionar(Criar(cenario, OcorrenciaDoItemDoEdital.Criar(cenario.ProcessoId, "item", 2), primeira, motivo, null));
        await cenario.Contexto.SaveChangesAsync();
        return (ultima.Id, outra.Id);
    }

    private static DecisaoDaHomologacaoDaInscricao Criar(CenarioDeDesignacaoParaAutorizacao cenario, OcorrenciaDoItemDoEdital ocorrencia,
        Guid inscricao, Guid motivo, Guid? anterior) => DecisaoDaHomologacaoDaInscricao.Registrar(ocorrencia, inscricao,
            cenario.VersaoId, cenario.Banca.BancaId, new(ResultadoDaDecisaoDaHomologacao.Deferida, motivo, null),
            new("conta-ficticia", null, CenarioDeDesignacaoParaAutorizacao.Inicio), anterior).Value!;
}
