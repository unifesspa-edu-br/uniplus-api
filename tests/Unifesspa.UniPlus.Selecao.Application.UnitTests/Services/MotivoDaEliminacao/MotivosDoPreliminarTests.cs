namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.MotivoDaEliminacao;

using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class MotivosDoPreliminarTests
{
    [Fact(DisplayName = "As mesmas causas repetem o motivo e os itens do preliminar")]
    public async Task LerAsync_MesmasCausas_RepeteMotivoEItens()
    {
        Cenario c = await Cenario.CriarAsync();
        ParecerVigenteDaClassificacao parecer = c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["2.1"]);
        c.Dados.ComVigentes(parecer);
        Result<MotivosRepetidos> resposta = await c.LerAsync();
        resposta.Value!.Inscricoes[parecer.Parecer.InscricaoId].ParecerId.Should().Be(parecer.Parecer.Id);
        resposta.Value.Inscricoes[parecer.Parecer.InscricaoId].EliminacaoPorParecer.Motivo.Should().Be("Condições do edital conferidas");
        resposta.Value.Inscricoes[parecer.Parecer.InscricaoId].EliminacaoPorParecer.ItensDescumpridos.Should().Equal("2.1");
        resposta.Value.VersaoConfiguracaoId.Should().Be(c.Dados.Calculo.VersaoConfiguracaoId);
    }

    [Fact(DisplayName = "Um parecer que não vale para o cálculo publicado não se repete")]
    public async Task LerAsync_ParecerDeOutroCalculo_NaoRepete()
    {
        Cenario c = await Cenario.CriarAsync();
        CalculoDaClassificacao outro = c.Dados.NovoCalculo(Unifesspa.UniPlus.Testes.Compartilhado.ResultadosDaClassificacaoDeTeste
            .ComMaisEliminadas(c.Dados.NoCalculo, soPelaRedacao: 1));
        c.Dados.ComVigentes(c.Dados.ParecerAnterior(outro, CenarioDoParecerDaClassificacao.Eliminada));
        (await c.LerAsync()).Value!.Inscricoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Uma causa diferente não repete o motivo anterior")]
    public async Task LerAsync_CausaDiferente_NaoRepete()
    {
        Cenario c = await Cenario.CriarAsync();
        const int pessoa = 7;
        c.Dados.ComVigentes(c.Dados.ParecerAnterior(c.Dados.Calculo, pessoa));
        CalculoDaClassificacao definitivo = c.Dados.NovoCalculo(ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(c.Dados.NoCalculo, 3));
        (await c.LerAsync(definitivo)).Value!.Inscricoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Uma eliminação nova não repete um motivo do preliminar")]
    public async Task LerAsync_EliminacaoNova_NaoRepete()
    {
        Cenario c = await Cenario.CriarAsync();
        CalculoDaClassificacao definitivo = c.Dados.NovoCalculo(ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(c.Dados.Pessoas, 1));
        (await c.LerAsync(definitivo)).Value!.Inscricoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "O definitivo publicado não usa um preliminar posterior a ele")]
    public async Task LerAsync_PreliminarPosteriorAoDefinitivo_NaoRepete()
    {
        Cenario c = await Cenario.CriarAsync();
        c.Dados.ComVigentes(c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada));
        (await c.LerAsync(publicadoEm: c.Ato.PublicadoEm)).Value!.Inscricoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem publicação do preliminar nenhum motivo se repete")]
    public async Task LerAsync_SemPublicacao_NaoRepete()
    {
        Cenario c = await Cenario.CriarAsync();
        c.Atos.ListarDoProcessoAsync(c.Dados.ProcessoId, Arg.Any<CancellationToken>()).Returns(Array.Empty<AtoDoProcesso>());
        (await c.LerAsync()).Value!.Inscricoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem cálculo ligado ao ato nenhum motivo se repete")]
    public async Task LerAsync_SemCalculoPublicado_NaoRepete()
    {
        Cenario c = await Cenario.CriarAsync();
        c.Publicacoes.ObterDoAtoAsync(c.Ato.Id, Arg.Any<CancellationToken>()).Returns((PublicacaoDoCalculo?)null);
        (await c.LerAsync()).Value!.Inscricoes.Should().BeEmpty();
    }

    private sealed class Cenario
    {
        internal required CenarioDoParecerDaClassificacao Dados { get; init; }
        internal required IAtoDoProcessoRepository Atos { get; init; }
        internal required IPublicacoesDoCalculoRepository Publicacoes { get; init; }
        internal required AtoDoProcesso Ato { get; init; }
        internal required MotivosDoPreliminar Servico { get; init; }
        internal required OcorrenciaDoItemDoEdital Item { get; init; }
        internal required ConfiguracaoVigente Versao { get; init; }

        internal static async Task<Cenario> CriarAsync()
        {
            CenarioDoParecerDaClassificacao dados = await CenarioDoParecerDaClassificacao.CriarAsync();
            AtoDoProcesso ato = dados.Publicar(dados.Calculo.ItemDoEdital);
            IAtoDoProcessoRepository atos = Substitute.For<IAtoDoProcessoRepository>();
            atos.ListarDoProcessoAsync(dados.ProcessoId, Arg.Any<CancellationToken>()).Returns(new[] { ato });
            IPublicacoesDoCalculoRepository publicacoes = Substitute.For<IPublicacoesDoCalculoRepository>();
            publicacoes.ObterDoAtoAsync(ato.Id, Arg.Any<CancellationToken>())
                .Returns(PublicacaoDoCalculo.Registrar(ato, dados.Calculo.Id, dados.Calculo.OcorrenciaDoItem()));
            return Montar(dados, atos, publicacoes, ato);
        }

        private static Cenario Montar(CenarioDoParecerDaClassificacao dados, IAtoDoProcessoRepository atos,
            IPublicacoesDoCalculoRepository publicacoes, AtoDoProcesso ato)
        {
            ConfiguracaoVigente versao = ComRegrasDeEliminacao(dados);
            ConfiguracaoVigenteDoProcesso configuracoes = new(dados.Processos, dados.Codecs);
            LeituraDosCiclosDosItens ciclos = new(atos, new(dados.Processos, dados.Codecs));
            PreliminarDeOrigem origem = new(new LeituraDasPublicacoesDaClassificacao(atos, configuracoes), ciclos);
            ProjecaoDosProdutosPrevistos.Declarado definitivo = ProjecaoDosProdutosPrevistos.Declarados(dados.Vigente.Configuracao)
                .First(produto => produto.Papel == PapelDaPublicacaoPrevista.Definitivo && produto.FaseChave == dados.Fase.Chave.Valor);
            return new() { Dados = dados, Atos = atos, Publicacoes = publicacoes, Ato = ato, Versao = versao,
                Item = OcorrenciaDoItemDoEdital.Criar(dados.ProcessoId, definitivo.Item.Chave, 1),
                Servico = new(origem, publicacoes, dados.Calculos, configuracoes, dados.Pareceres, dados.Motivos) };
        }

        private static ConfiguracaoVigente ComRegrasDeEliminacao(CenarioDoParecerDaClassificacao dados)
        {
            ConfiguracaoPublicada configuracao = VersaoComTresModalidades.De(dados.Vigente.Configuracao,
                [.. dados.Calculo.Ofertas.Select(static oferta => oferta.OfertaCursoOrigemId)]);
            EnvelopeReidratado original = dados.Vigente.Lida;
            EnvelopeReidratado envelope = new(configuracao, original.Dados, original.HashDocumento, original.FusoHorario,
                original.Retificacao, original.Conformidade, original.DadosDeCatalogo);
            dados.Codecs.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(Result<EnvelopeReidratado>.Success(envelope));
            return dados.Vigente with { Configuracao = configuracao, Lida = envelope };
        }

        internal Task<Result<MotivosRepetidos>> LerAsync(CalculoDaClassificacao? definitivo = null, DateTimeOffset? publicadoEm = null) =>
            Servico.LerAsync(Item, definitivo ?? Dados.Calculo, Versao, publicadoEm, CancellationToken.None);
    }
}
