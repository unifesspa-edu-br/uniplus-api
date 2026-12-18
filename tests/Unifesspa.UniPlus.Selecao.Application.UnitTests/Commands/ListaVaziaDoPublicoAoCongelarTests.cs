namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class ListaVaziaDoPublicoAoCongelarTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Recopiar_PublicoAcrescentadoComListaVazia_ConfereOrigem(bool retificacao, bool aceita)
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versao) = ProcessoPublicado();
        processo.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        servicos.Repositorio.ObterVersoesAsync(processo.Id, Arg.Any<CancellationToken>()).Returns([]);
        OrigemDoCongelamento origem = Origem(retificacao, versao, servicos);
        Result<RecopiadoAoCongelar> resultado = await servicos.Recopia().RecopiarAsync(processo, Catalogo(), origem, MunicipiosConferidosNoGeo.Nenhum, CancellationToken.None);
        resultado.IsSuccess.Should().Be(aceita, string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
        PredicadoDnfValidador.Validar(Predicado(), ContextoDoCatalogo.De(processo, CatalogoDoConjuntoBasico.Dados).Vocabulario)
            .Errors.Should().ContainSingle().Which.Error.Message.Should().Be("Informe ao menos um valor.");
    }

    [Fact]
    public async Task Recopiar_PublicoJaGravadoNaVersaoVigente_Aceita()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versao) = ProcessoPublicado();
        processo.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        servicos.Repositorio.ObterVersoesAsync(processo.Id, Arg.Any<CancellationToken>()).Returns([]);
        Result<EnvelopeReidratado> reidratada = servicos.Codecs.Reidratar(versao);
        reidratada.Value!.Configuracao.Avaliacao.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        OrigemDoCongelamento origem = new RetificacaoPeloDocumento(new(versao, PrecondicaoIfMatch.Curinga, "Correção", reidratada), ConfiguracaoDeTeste.SemAlteracoes);
        Result<RecopiadoAoCongelar> resultado = await servicos.Recopia().RecopiarAsync(processo, Catalogo(), origem, MunicipiosConferidosNoGeo.Nenhum, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
    }

    private static OrigemDoCongelamento Origem(bool retificacao, VersaoConfiguracao versao, ServicosDoCongelamentoDeTeste servicos) =>
        retificacao ? new RetificacaoPeloDocumento(new BaseDaRetificacao(versao, PrecondicaoIfMatch.Curinga, "Correção", servicos.Codecs.Reidratar(versao)), ConfiguracaoDeTeste.SemAlteracoes)
            : new PrimeiraPublicacao();

    private static PredicadoDnf Predicado() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar("COR_RACA", Operador.NenhumDe, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!)]).Value!;

    private static CatalogoVivo Catalogo()
    {
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Dados;
        return new(dados, dados.ToDictionary(static d => d.Codigo, StringComparer.Ordinal), DadosDeModalidadeDeTeste.DoCatalogo,
            new Dictionary<string, string>(), new Dictionary<Guid, TipoDocumentoView>(), [], new Dictionary<Guid, string>());
    }
}
