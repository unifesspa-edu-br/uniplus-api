namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.MotivoDaEliminacao;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDosMotivosDoPreliminar
{
    internal required CenarioDoParecerDaClassificacao Dados { get; init; }
    internal required IAtoDoProcessoRepository Atos { get; init; }
    internal required IPublicacoesDoCalculoRepository Publicacoes { get; init; }
    internal required AtoDoProcesso Ato { get; init; }
    internal required MotivosDoPreliminar Servico { get; init; }
    internal required OcorrenciaDoItemDoEdital Item { get; init; }
    internal required ConfiguracaoVigente Versao { get; init; }

    internal static async Task<CenarioDosMotivosDoPreliminar> CriarAsync()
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

    private static CenarioDosMotivosDoPreliminar Montar(CenarioDoParecerDaClassificacao dados, IAtoDoProcessoRepository atos,
        IPublicacoesDoCalculoRepository publicacoes, AtoDoProcesso ato)
    {
        ConfiguracaoVigente versao = ComRegrasDeEliminacao(dados);
        ConfiguracaoVigenteDoProcesso configuracoes = new(dados.Processos, dados.Codecs);
        LeituraDosCiclosDosItens ciclos = new(atos, new(dados.Processos, dados.Codecs));
        PreliminarDeOrigem origem = new(ciclos);
        ProjecaoDosProdutosPrevistos.Declarado definitivo = ProjecaoDosProdutosPrevistos.Declarados(dados.Vigente.Configuracao)
            .First(produto => produto.Papel == PapelDaPublicacaoPrevista.Definitivo && produto.FaseChave == dados.Fase.Chave.Valor);
        return new()
        {
            Dados = dados,
            Atos = atos,
            Publicacoes = publicacoes,
            Ato = ato,
            Versao = versao,
            Item = OcorrenciaDoItemDoEdital.Criar(dados.ProcessoId, definitivo.Item.Chave, 1),
            Servico = new(origem, publicacoes, dados.Calculos, configuracoes, dados.Pareceres, new(dados.Motivos))
        };
    }

    private static ConfiguracaoVigente ComRegrasDeEliminacao(CenarioDoParecerDaClassificacao dados)
    {
        ConfiguracaoPublicada configuracao = VersaoComTresModalidades.De(dados.Vigente.Configuracao,
            [.. dados.Calculo.Ofertas.Select(static oferta => oferta.OfertaCursoOrigemId)]);
        configuracao = new(configuracao.Cronograma, configuracao.Avaliacao, configuracao.Vagas, configuracao.Exigencias,
        configuracao.Coleta, configuracao.DivulgacaoETaxa, IdentificadorLegivel.Criar("ps-ficticio-2027").Value!)
        { Nome = "Processo Seletivo Fictício" };
        EnvelopeReidratado original = dados.Vigente.Lida;
        EnvelopeReidratado envelope = new(configuracao, original.Dados, original.HashDocumento, original.FusoHorario,
            original.Retificacao, original.Conformidade, original.DadosDeCatalogo);
        dados.Codecs.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(Result<EnvelopeReidratado>.Success(envelope));
        return dados.Vigente with { Configuracao = configuracao, Lida = envelope };
    }

    internal CalculoDaClassificacao PublicarNovoPreliminar()
    {
        OcorrenciaDoItemDoEdital item = OcorrenciaDoItemDoEdital.Criar(Dados.ProcessoId, Dados.Calculo.ItemDoEdital, 2);
        CalculoDaClassificacao calculo = CalculoDaClassificacao.Registrar(item, 1,
            new(Versao.VersaoConfiguracaoId, Dados.Etapa.Id, new string('b', 64)),
            ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(Dados.NoCalculo, soPelaRedacao: 1),
            new("conta-ficticia", "Servidora de Teste", Ato.PublicadoEm.AddMinutes(1)));
        AtoDoProcesso novo = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.CreateVersion7(), Dados.ProcessoId,
            "RESULTADO_CLASSIFICACAO", "Resultado", "2/2027", new DateOnly(2027, 1, 20), "Diretor", "ceps", "ps-ficticio-2027",
            Guid.CreateVersion7(), [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(
                IdentidadeDoItemDoEdital.DaChaveGravada(item.ItemDoEdital), 2, Ato.Id)), Ato.PublicadoEm.AddMinutes(1)).Value!;
        Atos.ListarDoProcessoAsync(Dados.ProcessoId, Arg.Any<CancellationToken>()).Returns([Ato, novo]);
        Publicacoes.ObterDoAtoAsync(novo.Id, Arg.Any<CancellationToken>()).Returns(PublicacaoDoCalculo.Registrar(novo, calculo.Id, item));
        Dados.Calculos.LerAsync(Dados.ProcessoId, calculo.Id, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(calculo);
        return calculo;
    }

    internal Task<Result<MotivosRepetidos>> LerAsync(CalculoDaClassificacao? definitivo = null) =>
        Servico.LerAsync(Item, definitivo ?? Dados.Calculo, Versao, [.. (definitivo ?? Dados.Calculo).Inscricoes.Select(static i => i.InscricaoId)], CancellationToken.None);
    internal LeituraDosDadosDoDocumento Leitura(CalculoDaClassificacao definitivo)
    {
        ILeitorDoCalculoInteiro calculos = Substitute.For<ILeitorDoCalculoInteiro>();
        calculos.LerAsync(Dados.ProcessoId, definitivo.Id, Arg.Any<CancellationToken>()).Returns(definitivo);
        INomesDasInscricoes nomes = Substitute.For<INomesDasInscricoes>();
        nomes.LerGravadosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        IInscricaoRepository inscricoes = Substitute.For<IInscricaoRepository>();
        inscricoes.ObterResumosAsync(Dados.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>())
            .Returns(chamada => [.. chamada.Arg<IReadOnlyList<Guid>>().Select((id, indice) => new ResumoDaInscricaoDoProcesso(
            id, (indice + 1).ToString("D8", System.Globalization.CultureInfo.InvariantCulture), SituacaoInscricao.Enviada, Guid.Empty, null, null, null, null, null))]);
        return new(calculos, new(Dados.Processos, Dados.Codecs), Dados.Pareceres, new(Dados.Motivos), inscricoes, nomes, Servico);
    }

}
