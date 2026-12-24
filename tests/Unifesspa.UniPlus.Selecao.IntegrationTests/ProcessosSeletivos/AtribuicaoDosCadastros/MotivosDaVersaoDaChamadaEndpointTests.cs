namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static LeituraPelaRotaDeTeste;

using Chamada = Unifesspa.UniPlus.Ingresso.Domain.Entities.Chamada;

[Collection(CascadingCollection.Name)]
public sealed class MotivosDaVersaoDaChamadaEndpointTests(CascadingFixture fixture)
{
    private const int ChamadaDaRetificacao = 100_000;
    private readonly List<Guid> _motivos = [];

    [Fact(DisplayName = "O cadastro aberto traz os motivos da versão que a chamada segue, mesmo depois da retificação")]
    public async Task Abrir_DepoisDaRetificacao_TrazOsMotivosDaVersaoDaChamada()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        DesignacaoNaBanca minha = await leitura.HabilitarAsync();
        Guid daAbertura = await leitura.Cenario.NovoCadastroConvocadoAsync(minha);
        Guid versaoRetificada = await RetificarAsync(leitura.Cenario);
        Guid original = await EscolherNaEtapaAsync(leitura.Cenario, entrada: 1, saida: 2);
        Guid daRetificacao = await EscolherNaEtapaAsync(leitura.Cenario, entrada: 2, saida: 0);
        Guid daChamadaNova = await NovoCadastroNaVersaoAsync(leitura.Cenario, versaoRetificada, minha);

        Guid[] daVersaoDaAbertura = await MotivosAsync(leitura, daAbertura);
        Guid[] daVersaoRetificada = await MotivosAsync(leitura, daChamadaNova);
        await RemoverMotivosAsync(leitura.Cenario.Designacoes.Contexto);

        daVersaoDaAbertura.Should().Equal(original);
        daVersaoRetificada.Should().Equal(daRetificacao);
    }

    private static async Task<Guid[]> MotivosAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro)
    {
        JsonElement aberto = await leitura.CorpoAsync(Cadastro(cadastro), "cadastro-da-banca-aberto");
        return [.. aberto.GetProperty("motivosDeDecisao").EnumerateArray()
            .Select(static motivo => motivo.GetProperty("motivoDeDecisaoId").GetGuid())];
    }

    private async Task<Guid> RetificarAsync(CenarioDeCadastrosDaBanca cenario)
    {
        await using UniPlusDbContext db = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        ProcessoSeletivo processo = (await ProcessoSeletivoRepositoryDeTeste.Criar(db)
            .ObterComConfiguracaoAsync(cenario.ProcessoId, CancellationToken.None))!;
        DadosEdital dados = DadosEdital.Criar("002/2026", CenarioDeDesignacaoParaAutorizacao.Inicio,
            CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(30), Guid.CreateVersion7()).Value!;
        VersaoConfiguracao versao = await PublicacaoDoProcessoDeTeste.GravarRetificacaoVigenteAPartirDeAsync(
            db, cenario.ProcessoId, processo, dados, DateTimeOffset.UtcNow);
        return versao.Id;
    }

    private async Task<Guid> EscolherNaEtapaAsync(CenarioDeCadastrosDaBanca cenario, int entrada, int saida)
    {
        UniPlusDbContext db = cenario.Designacoes.Contexto;
        Guid motivoId = await CadastrarMotivoAsync(db);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo
                (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao, subclassificacao, sentido,
                 etapa_processo_id, versao_do_edital_de_entrada, versao_do_edital_de_saida, created_at)
            SELECT {Guid.CreateVersion7()}, {cenario.ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido,
                {cenario.Banca.EtapaId!.Value}, {entrada}, NULLIF({saida}, 0), now()
            FROM selecao.motivos_de_decisao WHERE id = {motivoId}
            """);
        return motivoId;
    }

    private async Task<Guid> CadastrarMotivoAsync(UniPlusDbContext db)
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.NotaDaEtapa.Codigo(),
            $"VERSAO_{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício da etapa.", null, SentidoDoMotivo.Desfavoravel)).Value!;
        db.Add(motivo);
        await db.SaveChangesAsync();
        _motivos.Add(motivo.Id);
        return motivo.Id;
    }

    private static async Task<Guid> NovoCadastroNaVersaoAsync(CenarioDeCadastrosDaBanca cenario, Guid versao, DesignacaoNaBanca com)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = cenario.Designacoes;
        (Guid chamada, ConvocacaoDaChamada convocacao) = await ConvocarNaVersaoAsync(designacoes, versao);
        await EncaminhamentosDeTeste.IncluirDaChamadaAsync(designacoes, versao, chamada, convocacao, cenario.Banca.BancaId);
        await designacoes.Contexto.SaveChangesAsync();
        Guid encaminhamento = designacoes.Contexto.EncaminhamentosDaConvocacao.Local.Single(e => e.ConvocacaoId == convocacao.Id).Id;
        AvaliacaoDaConvocacao avaliacao = designacoes.Contexto.AvaliacoesDaConvocacao.Local.Single(a => a.EncaminhamentoId == encaminhamento);
        designacoes.Contexto.Add(avaliacao.Assumir(com, DateTimeOffset.UtcNow).Value!);
        await designacoes.Contexto.SaveChangesAsync();
        return avaliacao.Id;
    }

    // A chamada tem o período de envio já encerrado, como a dos demais cadastros.
    private static async Task<(Guid Chamada, ConvocacaoDaChamada Convocacao)> ConvocarNaVersaoAsync(
        CenarioDeDesignacaoParaAutorizacao designacoes, Guid versao)
    {
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(designacoes);
        Guid oferta = await designacoes.Contexto.Set<ConfiguracaoDistribuicaoVagas>().AsNoTracking()
            .Where(distribuicao => distribuicao.ProcessoSeletivoId == designacoes.ProcessoId)
            .Select(distribuicao => distribuicao.OfertaCursoOrigemId).SingleAsync();
        Chamada chamada = ProcessoComHabilitacaoDeTeste.NovaChamada(designacoes.ProcessoId, versao, "fase", ChamadaDaRetificacao);
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(designacoes.Contexto, chamada,
            () => ProcessoComHabilitacaoDeTeste.Grupo(oferta, "AC"), [convocacao.InscricaoId]);
        return (chamada.Id, convocacao with { Id = convocacoes[0] });
    }

    private async Task RemoverMotivosAsync(UniPlusDbContext db)
    {
        await db.MotivosDeDecisaoDoProcesso.Where(motivo => _motivos.Contains(motivo.MotivoDeDecisaoOrigemId)).ExecuteDeleteAsync();
        await db.MotivosDeDecisao.Where(motivo => _motivos.Contains(motivo.Id)).ExecuteDeleteAsync();
    }
}
