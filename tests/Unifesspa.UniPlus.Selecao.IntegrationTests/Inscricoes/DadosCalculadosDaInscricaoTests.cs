namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A leitura em bloco das respostas de que o enquadramento depende e a gravação do dado calculado que a inscrição enviada
/// ainda não tem (ADR-0181), contra o Postgres real: a resposta vai ao formulário da data de nascimento com a data de
/// referência e o registro no histórico, e quem perde a disputa da revisão desfaz tudo.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DadosCalculadosDaInscricaoTests(CascadingFixture fixture)
{
    private const string DataDeNascimento = "DATA_NASCIMENTO";
    private const string FaixaEtaria = "FAIXA_ETARIA";
    private static readonly DateOnly DataDaRetificacao = new(2026, 12, 1);
    private static readonly DateTimeOffset Instante = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "A leitura em bloco traz só os dados pedidos de cada inscrição, com a revisão lida")]
    public async Task LerAsync_DuasInscricoes_TrazSoOsDadosPedidos()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        (Guid primeira, Guid segunda) = (await InscreverAsync(escopo.ServiceProvider), await InscreverAsync(escopo.ServiceProvider));

        IReadOnlyList<RespostasLidas> lidas = await escopo.ServiceProvider.GetRequiredService<ILeitorDasRespostasDasInscricoes>()
            .LerAsync([primeira, segunda], new(new HashSet<string>(StringComparer.Ordinal) { DataDeNascimento, FaixaEtaria }, new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)));

        lidas.Select(static lida => lida.InscricaoId).Should().BeEquivalentTo([primeira, segunda]);
        lidas.Should().AllSatisfy(static lida =>
        {
            lida.Revisao.Should().Be(1);
            lida.Formulario.Preenchimento.Respostas.Keys.Should().Equal(DataDeNascimento);
            lida.Formulario.Derivados.Should().BeEmpty();
        });
    }

    [Fact(DisplayName = "A faixa etária vai ao formulário da data de nascimento, com a data de referência e o histórico, uma vez só e sem avançar a revisão de novo")]
    public async Task GravarAsync_FaixaEtariaAusente_GravaUmaVezComDataEHistorico()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Guid inscricao = await InscreverAsync(escopo.ServiceProvider);

        (await GravarAsync(escopo.ServiceProvider, inscricao, revisaoLida: 1)).Should().BeTrue();
        (await GravarAsync(escopo.ServiceProvider, inscricao, revisaoLida: 2)).Should().BeTrue();

        await using UniPlusDbContext leitura = NovoContexto(escopo.ServiceProvider);
        RespostaDaInscricaoRecord nascimento = await leitura.RespostasDaInscricao.SingleAsync(r => r.InscricaoId == inscricao && r.DadoCodigo == DataDeNascimento);
        RespostaDaInscricaoRecord faixa = await leitura.RespostasDaInscricao.SingleAsync(r => r.InscricaoId == inscricao && r.DadoCodigo == FaixaEtaria);
        faixa.Should().BeEquivalentTo(new { Origem = OrigemDaResposta.Calculada, DataDeReferencia = DataDaRetificacao, ValorNumero = 66m, nascimento.PreenchimentoId });
        HistoricoDaResposta historico = await leitura.Set<HistoricoDaResposta>().SingleAsync(h => h.InscricaoId == inscricao && h.DadoCodigo == FaixaEtaria);
        historico.Should().BeEquivalentTo(new { Autoria = AutoriaDoHistorico.Sistema, Operacao = OperacaoDoHistoricoDaResposta.Gravado, FaseChave = "INSCRICAO", RegistradoEm = Instante });
        (await leitura.Inscricoes.SingleAsync(i => i.Id == inscricao)).Revisao.Should().Be(2, "a segunda gravação não tem o que gravar e não avança a revisão");
    }

    [Theory(DisplayName = "A inscrição que avançou de revisão ou foi cancelada depois da leitura desfaz a gravação, inclusive a da outra inscrição")]
    [InlineData(2, SituacaoInscricao.Enviada)]
    [InlineData(1, SituacaoInscricao.Cancelada)]
    public async Task GravarAsync_InscricaoMudouDepoisDaLeitura_NadaFica(int revisao, SituacaoInscricao situacao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        (Guid mudada, Guid outra) = (await InscreverAsync(escopo.ServiceProvider), await InscreverAsync(escopo.ServiceProvider));
        await MudarAsync(escopo.ServiceProvider, mudada, revisao, situacao);

        (await GravacaoDeDadosCalculadosDeTeste.GravarAsync(escopo.ServiceProvider, [Faixa(outra, 1), Faixa(mudada, 1)], Instante)).Should().BeFalse();

        await using UniPlusDbContext leitura = NovoContexto(escopo.ServiceProvider);
        (await leitura.RespostasDaInscricao.AnyAsync(r => (r.InscricaoId == mudada || r.InscricaoId == outra) && r.DadoCodigo == FaixaEtaria)).Should().BeFalse();
        (await leitura.Set<HistoricoDaResposta>().AnyAsync(h => h.InscricaoId == mudada || h.InscricaoId == outra)).Should().BeFalse();
        (await leitura.Inscricoes.SingleAsync(i => i.Id == outra)).Revisao.Should().Be(1);
    }

    [Fact(DisplayName = "Inscrições lidas em revisões diferentes avançam cada uma a partir da sua, com a data de atualização")]
    public async Task GravarAsync_RevisoesDiferentes_AvancaCadaUma()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        (Guid primeira, Guid segunda) = (await InscreverAsync(escopo.ServiceProvider), await InscreverAsync(escopo.ServiceProvider));
        await MudarAsync(escopo.ServiceProvider, segunda, revisao: 4, SituacaoInscricao.Enviada);
        DateTimeOffset antes = DateTimeOffset.UtcNow.AddMinutes(-1);

        (await GravacaoDeDadosCalculadosDeTeste.GravarAsync(escopo.ServiceProvider, [Faixa(primeira, 1), Faixa(segunda, 4)], Instante)).Should().BeTrue();

        await using UniPlusDbContext leitura = NovoContexto(escopo.ServiceProvider);
        List<InscricaoRecord> gravadas = await leitura.Inscricoes.Where(i => i.Id == primeira || i.Id == segunda).ToListAsync();
        gravadas.ToDictionary(static i => i.Id, static i => i.Revisao).Should().BeEquivalentTo(new Dictionary<Guid, int> { [primeira] = 2, [segunda] = 5 });
        gravadas.Should().OnlyContain(i => i.UpdatedAt > antes);
    }

    [Fact(DisplayName = "A inscrição que o contexto já tinha carregada fica com a revisão nova, sem alteração pendente")]
    public async Task TentarAvancarRevisoesAsync_InscricaoCarregada_SincronizaARevisao()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Guid inscricao = await InscreverAsync(escopo.ServiceProvider);
        await using AsyncServiceScope outro = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = outro.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        InscricaoRecord carregada = await banco.Inscricoes.SingleAsync(i => i.Id == inscricao);

        (await outro.ServiceProvider.GetRequiredService<IInscricaoRepository>().TentarAvancarRevisoesAsync([inscricao], revisaoLida: 1)).Should().BeTrue();

        carregada.Revisao.Should().Be(2);
        banco.ChangeTracker.HasChanges().Should().BeFalse();
    }

    private static Task<bool> GravarAsync(IServiceProvider servicos, Guid inscricao, int revisaoLida) =>
        GravacaoDeDadosCalculadosDeTeste.GravarAsync(servicos, [Faixa(inscricao, revisaoLida)], Instante);

    private static DadoCalculadoAGravar Faixa(Guid inscricao, int revisaoLida) =>
        new(inscricao, revisaoLida, FaixaEtaria, JsonSerializer.SerializeToElement(66), DataDaRetificacao);

    private static async Task MudarAsync(IServiceProvider servicos, Guid inscricao, int revisao, SituacaoInscricao situacao)
    {
        await using UniPlusDbContext banco = NovoContexto(servicos);
        await banco.Inscricoes.Where(i => i.Id == inscricao)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Revisao, revisao).SetProperty(i => i.Situacao, situacao));
    }

    private static UniPlusDbContext NovoContexto(IServiceProvider servicos) =>
        servicos.CreateScope().ServiceProvider.GetRequiredService<UniPlusDbContext>();

    private static async Task<Guid> InscreverAsync(IServiceProvider servicos)
    {
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = await InscricoesDoEnemDeTeste.NovoProcessoAsync(banco);
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(banco, servicos.GetRequiredService<IUniPlusEncryptionService>(),
            servicos.GetRequiredService<IUniPlusBlindIndexService>(), new(processo.Id, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao: null));
        Guid preenchimento = await banco.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao).Select(static p => p.Id).SingleAsync();
        banco.RespostasDaInscricao.Add(NascimentoInformado(inscricao, preenchimento));
        await banco.SaveChangesAsync();
        return inscricao;
    }

    private static RespostaDaInscricaoRecord NascimentoInformado(Guid inscricao, Guid preenchimento) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        PreenchimentoId = preenchimento,
        DadoCodigo = DataDeNascimento,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Data,
        ValorData = new DateOnly(1960, 1, 10),
    };
}
