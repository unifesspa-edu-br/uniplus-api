namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class ListaVaziaNovaNaRetificacaoTests
{
    [Fact]
    public async Task Recopiar_PublicoNovoComListaVazia_RecusaUmaVez()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versao) = ProcessoPublicado();
        processo.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        servicos.Repositorio.ObterVersoesAsync(processo.Id, Arg.Any<CancellationToken>()).Returns([]);
        OrigemDoCongelamento origem = new RetificacaoPeloDocumento(new(versao, PrecondicaoIfMatch.Curinga, "Correção", servicos.Codecs.Reidratar(versao)), ConfiguracaoDeTeste.SemAlteracoes);
        Result<RecopiadoAoCongelar> resultado = await servicos.Recopia().RecopiarAsync(processo, Catalogo(), origem, MunicipiosConferidosNoGeo.Nenhum, CancellationToken.None);
        resultado.Errors.Should().ContainSingle(e => e.Error.Message.Contains("Informe ao menos um valor.", StringComparison.Ordinal));
        resultado.Errors.Should().NotContain(e => e.Error.Message.Contains("público impossível", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("COR_RACA", Operador.NenhumDe, true)]
    [InlineData("COR_RACA", Operador.AlgumDe, false)]
    [InlineData("OUTRO", Operador.NenhumDe, false)]
    public void ListasDaVersao_CondicaoDoPublico_ExigeMesmoDadoEOperador(string dado, Operador operador, bool aceita)
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versao) = ProcessoPublicado();
        ConfiguracaoPublicada vigente = ServicosDoCongelamentoDeTeste.Para(processo).Codecs.Reidratar(versao).Value!.Configuracao;
        vigente.Avaliacao.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        ListasVaziasJaGravadas listas = ListasVaziasDaVersaoPublicada.De(vigente);
        listas.Aceita(CondicaoDnf.Criar(dado, operador, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!).Should().Be(aceita);
    }

    private static PredicadoDnf Predicado() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar("COR_RACA", Operador.NenhumDe, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!)]).Value!;

    private static CatalogoVivo Catalogo()
    {
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Dados;
        return new(dados, dados.ToDictionary(static d => d.Codigo, StringComparer.Ordinal), DadosDeModalidadeDeTeste.DoCatalogo,
            new Dictionary<string, string>(), new Dictionary<Guid, TipoDocumentoView>(), [], new Dictionary<Guid, string>());
    }
}
