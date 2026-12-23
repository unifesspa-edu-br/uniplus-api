namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class RetificacaoDaOrdemDeAlocacaoTests
{
    private const string Codigo = "ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA";

    [Fact(DisplayName = "A versão nova da ordem de alocação entra no processo como está no catálogo")]
    public async Task AplicarAsync_VersaoTrocada_CopiaARegraDoCatalogo()
    {
        RegraCatalogo segunda = RegraCatalogoSeed.Itens.Single(static item => item.Codigo == Codigo && item.Versao == "v2").ParaRegraDoCatalogo();
        ProcessoSeletivo processo = NovoProcessoConforme();
        CenarioDoRascunho cadastros = new();
        cadastros.Regras.ListarPorReferenciasAsync(default!, default).ReturnsForAnyArgs([segunda]);

        Result<DocumentoAplicado> resultado = await AplicarAsync(cadastros, processo, trocada: true);

        resultado.Value!.Origem.PartesRecusadas.Should().BeEmpty();
        processo.Classificacao!.RegraOrdemAlocacao.Should().Be(segunda.Referencia());
    }

    [Fact(DisplayName = "A versão que não existe no catálogo é recusada no campo dela, e o processo fica com a regra que tinha")]
    public async Task AplicarAsync_VersaoForaDoCatalogo_RecusaNoCampo()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();

        Result<DocumentoAplicado> resultado = await AplicarAsync(new CenarioDoRascunho(), processo, trocada: true);

        resultado.Value!.Origem.PartesRecusadas.Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code)).Should().Equal(
            ("/classificacao/regraOrdemAlocacao", "ConfiguracaoClassificacao.RegraNaoEncontrada"));
        processo.Classificacao!.RegraOrdemAlocacao.Versao.Should().Be("v1");
    }

    [Fact(DisplayName = "Sem a troca, a ordem de alocação do processo não é relida")]
    public async Task AplicarAsync_SemTroca_NaoLeARegra()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        CenarioDoRascunho cadastros = new();

        Result<DocumentoAplicado> resultado = await AplicarAsync(cadastros, processo, trocada: false);

        resultado.Value!.Origem.PartesRecusadas.Should().BeEmpty();
        await cadastros.Regras.DidNotReceiveWithAnyArgs().ListarPorReferenciasAsync(default!, default);
    }

    private static Task<Result<DocumentoAplicado>> AplicarAsync(CenarioDoRascunho cadastros, ProcessoSeletivo processo, bool trocada)
    {
        VersaoConfiguracao versao = Publicar(processo);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterVersoesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), cadastros.Esquema);
        AplicacaoDoDocumentoDaRetificacao servico = new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados),
            new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(repositorio, Substitute.For<IRegistroCodecsEnvelope>()), comparacao), comparacao);
        return servico.AplicarAsync(Documento(trocada), versao, processo, new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow)), CancellationToken.None);
    }

    private static DocumentoDaRetificacao Documento(bool trocada) => new(
        new(trocada ? [new("/classificacao", null, "regraOrdemAlocacao/versao", "/classificacao/regraOrdemAlocacao/versao", TipoDaAlteracao.CampoAlterado)] : []),
        new([], []),
        new(new(null, null, null, null, null, null, null), []) { Classificacao = new(null, null, null, null, new(Codigo, "v2"), null, null) },
        new JsonObject());
}
