namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ObterConformidadeDoRascunhoQueryHandlerTests
{
    private const string SentinelaDigitada = "SENTINELA_DIGITADA_PELA_PESSOA";

    private readonly CenarioDoPainelDoRascunho _cenario = new();

    private static string[] CodigosPendentes(ConformidadeProcessoSeletivoDto painel) =>
        [.. painel.Itens.Where(static item => !item.Ok).Select(static item => item.Codigo)];

    private static string DocumentoComFaseDeTipoDesconhecido() => $$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "identificacao": { "nome": "{{SentinelaDigitada}}", "unidadeAdministradoraCodigo": "CEPS" },
          "cronograma": { "fases": [ { "chave": "{{SentinelaDigitada}}", "tipoFaseCodigo": "{{SentinelaDigitada}}", "unidadeResponsavelCodigo": "CEPS" } ] },
          {{CenarioDoRascunho.SemProvaPresencial}} }
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Painel_PreenchimentoRecusado_ConsideraMomentoDoDocumento(bool temMomento)
    {
        JsonObject documento = JsonNode.Parse(DocumentoComFaseDeTipoDesconhecido())!.AsObject();
        documento["preenchimentoDasVagas"] = temMomento
            ? JsonNode.Parse("""{"regraDoMomentoDoRemanejamento":{"codigo":"MOMENTO","versao":"v1"}}""") : new JsonObject();
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento.ToJsonString());

        ConformidadeProcessoSeletivoDto painel = (await _cenario.PainelAsync(rascunho.Id)).Value!.Corpo;

        painel.Itens.Should().Contain(item => item.Codigo.Contains(PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria, StringComparison.Ordinal));
        painel.Itens.Any(item => !item.Ok && item.Codigo.Contains(PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria, StringComparison.Ordinal)).Should().Be(!temMomento);
    }

    [Fact(DisplayName = "O painel traz o id do rascunho como id do processo e a revisão do rascunho lido")]
    public async Task Painel_TrazOIdEARevisaoDoRascunho()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>> resultado = await _cenario.PainelAsync(rascunho.Id);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Corpo.ProcessoSeletivoId.Should().Be(rascunho.Id);
        resultado.Value.Revisao.Should().Be(rascunho.ETag);
    }

    [Fact(DisplayName = "O painel do rascunho não grava o rascunho nem o processo e não gera evento, mesmo com a recópia do conjunto básico")]
    public async Task Painel_NaoGravaENaoGeraEvento()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        await _cenario.PainelAsync(rascunho.Id);

        _cenario.Rascunho.Rascunhos.DidNotReceiveWithAnyArgs().Remover(default!);
        await _cenario.Rascunho.Rascunhos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        _cenario.Servicos.Repositorio.ReceivedCalls().Should().NotContain(chamada => chamada.GetMethodInfo().Name.StartsWith("Adicionar", StringComparison.Ordinal)
            || chamada.GetMethodInfo().Name.StartsWith("Remover", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "O painel de documento sem tipo de processo nem origem dos candidatos mostra os dois itens da identificação pendentes")]
    public async Task Painel_SemTipoNemOrigem_MostraOsItensDaIdentificacaoPendentes()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        ConformidadeProcessoSeletivoDto painel = (await _cenario.PainelAsync(rascunho.Id)).Value!.Corpo;

        CodigosPendentes(painel).Should().Contain(["tipo_processo_nao_declarado", "origem_candidatos_nao_declarada"])
            .And.NotContain(["nome_do_processo_nao_declarado", "unidade_administradora_nao_declarada"]);
    }

    [Fact(DisplayName = "A parte do documento que a leitura recusou vira item pendente, com o código da recusa e a posição enviada")]
    public async Task Painel_ParteRecusada_ViraItemPendente()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, DocumentoComFaseDeTipoDesconhecido());

        ConformidadeProcessoSeletivoDto painel = (await _cenario.PainelAsync(rascunho.Id)).Value!.Corpo;

        painel.Itens.Should().Contain(item =>
            !item.Ok && item.Codigo.Contains(":/cronograma/fases/0", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Nenhum item nem código do painel repete o texto digitado no documento")]
    public async Task Painel_NaoRepeteTextoDigitado()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, DocumentoComFaseDeTipoDesconhecido());

        ConformidadeProcessoSeletivoDto painel = (await _cenario.PainelAsync(rascunho.Id)).Value!.Corpo;

        painel.Itens.Should().NotBeEmpty().And.NotContain(item => item.Codigo.Contains(SentinelaDigitada, StringComparison.Ordinal) || item.Mensagem.Contains(SentinelaDigitada, StringComparison.Ordinal));
        painel.Avisos.Should().NotContain(aviso => aviso.Mensagem.Contains(SentinelaDigitada, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "O painel do rascunho nunca traz o item da versão publicada ilegível")]
    public async Task Painel_NuncaTrazOItemDaVersaoPublicada()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        ConformidadeProcessoSeletivoDto painel = (await _cenario.PainelAsync(rascunho.Id)).Value!.Corpo;

        painel.Itens.Should().NotContain(static item => item.Codigo == "cronograma_versao_publicada_legivel");
    }

    [Fact(DisplayName = "O painel não grava nada e não bloqueia o rascunho")]
    public async Task Painel_NaoGravaNemBloqueia()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);
        string revisaoAntes = rascunho.ETag;

        await _cenario.PainelAsync(rascunho.Id);

        rascunho.ETag.Should().Be(revisaoAntes);
        await _cenario.Rascunho.Rascunhos.DidNotReceiveWithAnyArgs().ObterParaMutacaoAsync(default, default);
        await _cenario.Rascunho.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "Sem permissão de configurar na unidade do rascunho, a recusa é a do processo não encontrado, antes de ler o documento")]
    public async Task SemPermissao_RecusaComoNaoEncontradoAntesDeLerODocumento()
    {
        _cenario.Rascunho.NaoPodeConfigurarEm(CenarioDoRascunho.Ceps);
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>> resultado = await _cenario.PainelAsync(rascunho.Id);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        await _cenario.Rascunho.Unidades.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }

    [Fact(DisplayName = "O rascunho inexistente ou já publicado recebe a mesma recusa de quem não tem permissão")]
    public async Task RascunhoInexistenteOuPublicado_TemAMesmaRecusaDeQuemNaoTemPermissao()
    {
        _cenario.Rascunho.NaoPodeConfigurarEm(CenarioDoRascunho.Ceps);
        RascunhoDeProcessoSeletivo existente = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);
        Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>> semPermissao = await _cenario.PainelAsync(existente.Id);

        Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>> inexistente = await _cenario.PainelAsync(Guid.CreateVersion7());

        inexistente.Errors.Should().BeEquivalentTo(semPermissao.Errors);
    }

    [Fact(DisplayName = "A ordem é: acesso, instante, leitura do documento")]
    public async Task Ordem_AcessoInstanteLeituraDoDocumento()
    {
        List<string> ordem = [];
        TimeProvider relogio = RelogioQueRegistraAOrdem(ordem);
        RascunhoDeProcessoSeletivo rascunho = _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        await ObterConformidadeDoRascunhoQueryHandler.Handle(
            new ObterConformidadeDoRascunhoQuery(rascunho.Id),
            _cenario.Rascunho.Rascunhos,
            _cenario.Rascunho.Verificador,
            new LeituraDoInstanteDoComando(relogio, new ResolvedorFusoDeTeste()),
            _cenario.Montagem,
            _cenario.Servicos.Avaliacao(),
            CancellationToken.None);

        ordem.Distinct().Should().ContainInOrder("acesso", "instante", "documento");
    }

    private TimeProvider RelogioQueRegistraAOrdem(List<string> ordem)
    {
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.Zero));
        relogio.When(static r => r.GetUtcNow()).Do(_ => ordem.Add("instante"));
        _cenario.Rascunho.Verificador.WhenForAnyArgs(static v => v.ExigirAsync(default!, default, default)).Do(_ => ordem.Add("acesso"));
        _cenario.Rascunho.Unidades.WhenForAnyArgs(static u => u.ListarPorCodigosAsync(default!, default)).Do(_ => ordem.Add("documento"));

        return relogio;
    }
}
