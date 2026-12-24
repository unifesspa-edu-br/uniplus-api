namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Um processo publicado em que uma fase decide a classificação, com os atos e os cálculos que os testes ligam.</summary>
internal sealed class CenarioDoDefinitivoDaClassificacao
{
    private readonly IPublicacoesDoCalculoRepository _publicacoes = Substitute.For<IPublicacoesDoCalculoRepository>();

    internal CenarioDoDefinitivoDaClassificacao() => Edital.Cronograma([Decidindo(FaseDoResultado(Preliminar, Definitivo))], []);

    internal CenarioDosProdutosPrevistos Edital { get; } = new();

    internal ProdutoDaFase Preliminar { get; } = ProdutoDaFase.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Preliminar);

    internal ProdutoDaFase Definitivo { get; } = ProdutoDaFase.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Definitivo);

    internal Guid ProcessoId => Edital.ProcessoId;

    internal ConfiguracaoVigenteDoProcesso Configuracoes => new(Edital.Processos, Edital.Codecs);

    internal LeituraDoDefinitivoDaClassificacao Leitura => new(
        Configuracoes,
        new(new LeituraDosCiclosDosItens(Edital.Atos, new DeclaracoesDeCicloNovoDasVersoes(Edital.Processos, Edital.Codecs)), _publicacoes),
        new RelogioFixo(CenarioDosProdutosPrevistos.Agora));

    /// <summary>Publica o item em um ato que publica o cálculo, e devolve os dois.</summary>
    internal ResultadoPublicadoDoItem.ComCalculo PublicarComCalculo(Guid produtoId)
    {
        AtoDoProcesso ato = Edital.Publicar(CenarioDosProdutosPrevistos.Materia, produtoId);
        PublicacaoDoCalculo publicacao = PublicacaoDoCalculo.Registrar(
            ato, Guid.CreateVersion7(), OcorrenciaDoItemDoEdital.Criar(ProcessoId, ato.ItemDoEdital!, ato.CicloDoItem!.Value));
        _publicacoes.ObterDoAtoAsync(ato.Id, Arg.Any<CancellationToken>()).Returns(publicacao);
        return new(ato.Id, publicacao.CalculoId);
    }

    /// <summary>Publica outra versão do processo, que não é a vigente, com a configuração informada.</summary>
    internal Guid VersaoCom(EnvelopeReidratado envelope)
    {
        VersaoConfiguracao versao = ApoioDaListaDeInscricoes.NovaVersao(ProcessoId, CenarioDosProdutosPrevistos.Versao);
        Edital.Processos.ObterVersaoDoProcessoAsync(ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        Edital.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(envelope));
        return versao.Id;
    }

    internal static FaseCronograma FaseDoResultado(params ProdutoDaFase[] produtos) => CenarioDosProdutosPrevistos.Fase("RESULTADO", 1, produtos);

    internal static FaseCronograma Decidindo(FaseCronograma fase) => FaseComTiposDeDecisaoBuilder.Reconstituir(fase, ["CLASSIFICACAO"]);
}
