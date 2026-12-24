namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O detalhe de um cálculo antigo continua com os nomes do edital que ele leu, mesmo depois de uma retificação.</summary>
public sealed class ConsultaDosCalculosDaClassificacaoTests
{
    private static readonly Guid Curso = Guid.CreateVersion7();
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly ProdutoDaFase _item = ProdutoDaFase.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ILeitorDosCalculosDaClassificacao _calculos = Substitute.For<ILeitorDosCalculosDaClassificacao>();

    [Fact(DisplayName = "O detalhe traz os nomes do curso e da modalidade na versão do edital que o cálculo leu, e não os da vigente")]
    public async Task DetalharAsync_EditalRetificadoDepoisDoCalculo_NomesDaVersaoDoCalculo()
    {
        VersaoConfiguracao doCalculo = await PublicarAsync(OfertaCursoDeTeste.Pedagogia, "Ampla concorrência original");
        VersaoConfiguracao vigente = await PublicarAsync(OfertaCursoDeTeste.Medicina, "Ampla concorrência retificada");
        CalculoDaClassificacao calculo = Registrar(doCalculo.Id);

        Result<DetalheDoCalculoDaClassificacaoDto> detalhe = await Consulta().DetalharAsync(new(_cenario.ProcessoId,
            new(_item.Id, vigente.Id, new(Guid.CreateVersion7(), UnidadesDeTeste.Ceps.OrigemId)), calculo.Id), CancellationToken.None);

        CursoNoCalculoDto curso = detalhe.Value!.Cursos.Should().ContainSingle().Which;
        curso.Nome.Should().Be("Pedagogia");
        curso.Modalidades.Should().ContainSingle().Which.Nome.Should().Be("Ampla concorrência original");
    }

    [Theory(DisplayName = "O detalhe diz, pela permissão de cada um, se a lista das pessoas traz o nome e o que indica a modalidade, sem registrar acesso")]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task DetalharAsync_DizOQueAContaPodeVer(bool podeVerNome, bool podeVerModalidade)
    {
        VersaoConfiguracao versao = await PublicarAsync(OfertaCursoDeTeste.Medicina, "Ampla concorrência");
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta(podeVerNome, podeVerModalidade);

        Result<DetalheDoCalculoDaClassificacaoDto> detalhe = await Consulta(conta, "IDENTIFICADOR").DetalharAsync(new(_cenario.ProcessoId,
            new(_item.Id, versao.Id, new(Guid.CreateVersion7(), UnidadesDeTeste.Ceps.OrigemId)), Registrar(versao.Id).Id), CancellationToken.None);

        (detalhe.Value!.PodeVerNome, detalhe.Value.PodeVerModalidade).Should().Be((podeVerNome, podeVerModalidade));
        await conta.NaoExigiuNadaAsync();
        await conta.NaoRegistrouNadaAsync();
        await conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Theory(DisplayName = "Quando outra versão do processo torna o nome sensível, só diz que mostra o nome a quem vê dados sensíveis; se uma não o pede, a ninguém")]
    [InlineData("SENSIVEL", true, false, false)]
    [InlineData("SENSIVEL", false, true, true)]
    [InlineData(null, true, true, false)]
    public async Task DetalharAsync_NomeSensivel_SegueAMesmaDecisaoDaLista(string? classeNaOutraVersao, bool identificadores, bool sensiveis, bool podeVerNome)
    {
        VersaoConfiguracao versao = await PublicarAsync(OfertaCursoDeTeste.Medicina, "Ampla concorrência");
        DecisoesDeAcessoDeTeste conta = ConsultaDasPessoasDoCalculoTests.Conta(identificadores, sensiveis);

        Result<DetalheDoCalculoDaClassificacaoDto> detalhe = await Consulta(conta, "IDENTIFICADOR", classeNaOutraVersao).DetalharAsync(new(_cenario.ProcessoId,
            new(_item.Id, versao.Id, new(Guid.CreateVersion7(), UnidadesDeTeste.Ceps.OrigemId)), Registrar(versao.Id).Id), CancellationToken.None);

        (detalhe.Value!.PodeVerNome, detalhe.Value.PodeVerModalidade).Should().Be((podeVerNome, sensiveis));
    }

    private ConsultaDosCalculosDaClassificacao Consulta() => Consulta(ConsultaDasPessoasDoCalculoTests.Conta(), "IDENTIFICADOR");

    private ConsultaDosCalculosDaClassificacao Consulta(DecisoesDeAcessoDeTeste conta, params string?[] classesDoNome)
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.ProcessoComNome(_cenario.ProcessoId, classesDoNome);
        return new(new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs),
            new LeituraDaOcorrenciaDoItem(new LeituraDosCiclosDosItens(_cenario.Atos, new DeclaracoesDeCicloNovoDasVersoes(_cenario.Processos, _cenario.Codecs))),
            Substitute.For<ILeitorDoUltimoCalculoDaClassificacao>(), _calculos, new LeituraDireta(),
            new ProjetorDasPessoasDoCalculo(new ProjetorDeItens(conta.Verificador, Substitute.For<IDecisoesDaRequisicao>()), conta.Verificador,
                new AcessoAsInscricoesExibidas(conta.Verificador), processos, codecs));
    }

    private CalculoDaClassificacao Registrar(Guid versao)
    {
        ClassificacaoConcluida resultado = new([new(Curso, [], [new("AC", 50, 0, 50, 0, 0, null)], [], null)], [new(Curso, [new("AC", [])])]);
        CalculoDaClassificacao calculo = CalculoDaClassificacao.Registrar(OcorrenciaDoItemDoEdital.Criar(_cenario.ProcessoId, "resultado", 1), 1,
            new(versao, Guid.CreateVersion7(), new string('b', 64)), resultado, new("conta-do-ceps", "Servidora de Teste", CenarioDosProdutosPrevistos.Agora));
        QuantidadesDaOferta oferta = new(Curso, SituacaoDaOfertaNoCalculo.Concluida, 0, 0, [new(calculo.Ofertas.Single().Vagas.Single(), 0, 0, 0)]);
        _calculos.ObterAsync(_cenario.ProcessoId, Arg.Any<string>(), calculo.Id, Arg.Any<CancellationToken>())
            .Returns(new QuantidadesDoCalculo(calculo, new(0, 0, 0, 0, 50, 0, 0), [oferta]));
        return calculo;
    }

    private async Task<VersaoConfiguracao> PublicarAsync(CopiaDaOfertaDeCurso curso, string nomeDaModalidade)
    {
        _cenario.Cronograma([CenarioDosProdutosPrevistos.Fase("RESULTADO", 1, _item)]);
        VersaoConfiguracao versao = (await _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, CenarioDosProdutosPrevistos.Agora, CancellationToken.None))!;
        EnvelopeReidratado lido = _cenario.Codecs.Reidratar(versao).Value!;
        _cenario.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new(ComVagas(lido.Configuracao, Vagas(lido.Configuracao.Vagas, curso, nomeDaModalidade)),
            lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo)));
        _cenario.Processos.ObterVersaoDoProcessoAsync(_cenario.ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        return versao;
    }

    private static ConfiguracaoPublicada ComVagas(ConfiguracaoPublicada publicada, VagasDeclaradas vagas) => new(
        publicada.Cronograma, publicada.Avaliacao, vagas, publicada.Exigencias, publicada.Coleta, publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel);

    private static VagasDeclaradas Vagas(VagasDeclaradas vagas, CopiaDaOfertaDeCurso curso, string nomeDaModalidade)
    {
        ConfiguracaoDistribuicaoVagas oferta = ConfiguracaoDistribuicaoVagas.Criar(Curso, new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 50,
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)),
            Modalidades = [ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla,
                ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { Nome = nomeDaModalidade, RegraRemanejamento = null, BaseLegal = "base legal" }, 50).Value!],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = curso }).Value!;
        PreenchimentoDasVagas preenchimento = RegrasDoPreenchimentoDasVagas.Planejar([oferta],
            RegrasDoPreenchimentoDeTeste.Ampla(RegrasDoPreenchimentoDeTeste.Ocupacao, RegrasDoPreenchimentoDeTeste.Quadro)).Value!;
        return new([oferta], vagas.OpcoesDeCurso, vagas.AplicaFada, vagas.Fada, vagas.Cascata, vagas.AtendimentoEspecializado, preenchimento);
    }

    private sealed class LeituraDireta : ILeituraNoMesmoInstante
    {
        public Task<T> LerAsync<T>(Func<CancellationToken, Task<T>> leitura, CancellationToken cancellationToken) => leitura(cancellationToken);
    }
}
