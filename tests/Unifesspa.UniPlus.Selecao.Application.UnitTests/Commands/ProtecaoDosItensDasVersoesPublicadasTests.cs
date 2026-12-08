namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoCitadoDeTeste;

public sealed class ProtecaoDosItensDasVersoesPublicadasTests
{
    private const string HipoteseAtual = "EXECUCAO_POLITICAS_PUBLICAS";
    private const string FinalidadeAtual = "Finalidade corrigida no catálogo.";
    private const string DescricaoAtual = "Descrição corrigida no catálogo.";
    private const string ComponenteAtual = "MOEDA";

    [Theory(DisplayName = "Retificar conserva a hipótese e a finalidade publicadas e adota a apresentação atual, com uma ou duas versões")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_DadoJaColetado_ConservaProtecaoPublicadaEAtualizaApresentacao(bool duasVersoes)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        EnvelopeReidratado publicado = await PrepararHistoricoAsync(cenario, duasVersoes);
        DadoColetado itemPublicado = publicado.Configuracao.Coleta.Itens.Single(static f => f.DadoCodigo == Dado);
        (string hipotese, string finalidade) = (itemPublicado.HipoteseLegal, itemPublicado.FinalidadeTratamento);
        await CorrigirCatalogoAsync(cenario);

        (Result resposta, _) = await cenario.RetificarAsync();

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        hipotese.Should().NotBe(HipoteseAtual);
        finalidade.Should().NotBe(FinalidadeAtual);
        DadoColetado congelado = cenario.EntradaCanonicalizada!.Processo.DadosColetados.Single(static f => f.DadoCodigo == Dado);
        (congelado.HipoteseLegal, congelado.FinalidadeTratamento, congelado.Descricao, congelado.ComponenteExibicao)
            .Should().Be((hipotese, finalidade, DescricaoAtual, ComponenteAtual));
    }

    [Fact(DisplayName = "Retificar copia a hipótese, a finalidade e a apresentação atuais do dado ausente das versões publicadas")]
    public async Task Retificar_DadoNovo_CopiaProtecaoEApresentacaoAtuais()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado(new SituacaoDoDadoCitado { ComItemNovo = true });
        EnvelopeReidratado publicado = await PrepararHistoricoAsync(cenario, duasVersoes: false);
        publicado.Configuracao.Coleta.Itens.Should().NotContain(static f => f.DadoCodigo == DadoNovo);
        await CorrigirCatalogoAsync(cenario);

        (Result resposta, _) = await cenario.RetificarAsync();

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        DadoColetado congelado = cenario.EntradaCanonicalizada!.Processo.DadosColetados.Single(static f => f.DadoCodigo == DadoNovo);
        (congelado.HipoteseLegal, congelado.FinalidadeTratamento, congelado.Descricao, congelado.ComponenteExibicao)
            .Should().Be((HipoteseAtual, FinalidadeAtual, DescricaoAtual, ComponenteAtual));
    }

    [Fact(DisplayName = "Retificar recusa hipótese e finalidade históricas divergentes mesmo com o item igual ao vigente")]
    public async Task Retificar_HistoricoComProtecaoDivergente_Recusa()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        EnvelopeReidratado vigente = await PrepararHistoricoAsync(cenario, duasVersoes: true);
        await DivergirProtecaoDaPrimeiraVersaoAsync(cenario, vigente);

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        string caminho = $"/formularios/0/itens/{FormularioDeTeste.IndiceDoItemDaInscricao(cenario.Processo, Dado)}";
        resposta.Errors.Select(static causa => (causa.Field, causa.Error.Code)).Should().Equal(
            (caminho, CodigoDaRecusaDoEixoAlterado), (caminho, CodigoDaRecusaDoEixoAlterado));
        resposta.Errors[0].Error.Message.Should().Contain(Dado).And.Contain("hipótese legal");
        resposta.Errors[1].Error.Message.Should().Contain(Dado).And.Contain("finalidade");
        eventos.Should().BeEmpty();
        cenario.Processo.DomainEvents.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static async Task DivergirProtecaoDaPrimeiraVersaoAsync(CenarioDeRetificacaoPublicada cenario, EnvelopeReidratado vigente)
    {
        IReadOnlyList<VersaoConfiguracao> versoes = await cenario.Servicos.Repositorio.ObterVersoesAsync(cenario.Processo.Id, CancellationToken.None);
        ProcessoSeletivo antigo = ProcessoSeletivoConformeBuilder.Criar("PS Item publicado");
        DadoColetado item = DadoColetadoDeTeste.Como(Item(TipoDeCampo.SimOuNao)).ComProtecao(HipoteseAtual, FinalidadeAtual).Construir();
        antigo.DefinirItens([item]).IsSuccess.Should().BeTrue();
        EnvelopeReidratado historico = new(
            VersoesPublicadasDeTeste.DoProcesso(antigo),
            vigente.Dados, vigente.HashDocumento, vigente.FusoHorario, null, null,
            new DadosDeCatalogoDaConfiguracaoPublicada(vigente.DadosDeCatalogo.MetadadosDadosCongelados));
        cenario.Servicos.Codecs.Reidratar(versoes[0]).Returns(Result<EnvelopeReidratado>.Success(historico));
    }

    private static async Task<EnvelopeReidratado> PrepararHistoricoAsync(CenarioDeRetificacaoPublicada cenario, bool duasVersoes)
    {
        VersaoConfiguracao vigente = (await cenario.Servicos.Repositorio.ObterVersaoAtualAsync(cenario.Processo.Id, CancellationToken.None))!;
        EnvelopeReidratado envelope = cenario.Servicos.Codecs.Reidratar(vigente).Value!;
        if (duasVersoes)
        {
            AcrescentarVersaoComOsMesmosEixos(cenario, vigente, envelope);
        }

        return envelope;
    }

    private static void AcrescentarVersaoComOsMesmosEixos(CenarioDeRetificacaoPublicada cenario, VersaoConfiguracao anterior, EnvelopeReidratado envelope)
    {
        VersaoConfiguracao sucessora = VersaoConfiguracao.Suceder(
            anterior, new DocumentoCongelado(anterior.ConfiguracaoCongeladaCanonica, anterior.SchemaVersion, anterior.AlgoritmoHash, anterior.AtoCriadorHash),
            Guid.CreateVersion7(), "teste", anterior.VigenteAPartirDe);
        CertameDivulgado divulgado = CertameDivulgadoDeTeste.DaVersao(anterior);
        divulgado.Avancar(new(sucessora.NumeroVersao, sucessora.AtoCriadorId, sucessora.HashConfiguracao, "1", "{}", sucessora.VigenteAPartirDe),
            new FacetasDoCertameDivulgado("processo-teste", "Processo de teste", "001/2026", [], anterior.VigenteAPartirDe, anterior.VigenteAPartirDe.AddDays(30)));
        divulgado.AbrirEntradaDoAto(new(sucessora.AtoCriadorId, sucessora.NumeroVersao, "Ato", null, anterior.AtoCriadorId, null, new DateOnly(2026, 12, 10)));
        cenario.Servicos.Certames.ObterParaMutacaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(divulgado);
        cenario.Servicos.Codecs.Reidratar(sucessora).Returns(Result<EnvelopeReidratado>.Success(envelope));
        cenario.Servicos.Repositorio.ObterVersaoAtualAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(sucessora);
        cenario.Servicos.Repositorio.ObterVersoesAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns([anterior, sucessora]);
    }

    private static async Task CorrigirCatalogoAsync(CenarioDeRetificacaoPublicada cenario)
    {
        IReadOnlyList<DadoCandidatoView> catalogo = await cenario.Servicos.CatalogoDeDados.ListarAsync(CancellationToken.None);
        cenario.Servicos.CatalogoDeDados.ListarAsync(Arg.Any<CancellationToken>()).Returns(
            [.. catalogo.Select(static f => f.Codigo is Dado or DadoNovo ? f with
            {
                HipoteseLegal = CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(HipoteseAtual)),
                FinalidadeTratamento = FinalidadeAtual,
                Descricao = DescricaoAtual,
                ComponenteExibicao = CodigoComRotulo<ComponenteDeExibicao>.De(CatalogoDe<ComponenteDeExibicao>.Obter(ComponenteAtual)),
            } : f)]);
    }
}
