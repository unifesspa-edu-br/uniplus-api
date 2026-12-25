namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class VinculoDosConvocadosTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Helena = Guid.CreateVersion7();
    private static readonly Guid Bruno = Guid.CreateVersion7();
    private static readonly Guid Leandro = Guid.CreateVersion7();

    private readonly IChamadasPublicadasReader _chamadas = Substitute.For<IChamadasPublicadasReader>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IConsultasDeVinculoRepository _guardadas = Substitute.For<IConsultasDeVinculoRepository>();
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly List<VersaoConfiguracao> _versoes = [];
    private readonly List<ChamadaPublicadaView> _publicadas = [];

    [Fact(DisplayName = "Cada convocado tem a própria situação, e quem não tem resposta aparece como não verificado")]
    public async Task Ler_RespostasDiferentes_CadaUmComASua()
    {
        Guid chamada = Chamar(Publicar(ComVinculo()));
        Guardadas(1, (Helena, true), (Bruno, false));

        (await LerAsync(chamada)).Value.Should().BeEquivalentTo(new Dictionary<Guid, SituacaoDoVinculoAtivo>
        {
            [Helena] = SituacaoDoVinculoAtivo.ComVinculo,
            [Bruno] = SituacaoDoVinculoAtivo.SemVinculo,
            [Leandro] = SituacaoDoVinculoAtivo.Pendente,
        });
    }

    [Fact(DisplayName = "A resposta de outra chamada não vale")]
    public async Task Ler_RespostaDeOutraChamada_NaoVerificado()
    {
        VersaoConfiguracao versao = Publicar(ComVinculo());
        Chamar(versao);
        Guid segunda = Chamar(versao);
        Guardadas(1, (Helena, true));

        (await LerAsync(segunda)).Value!.Values.Should().OnlyContain(static situacao => situacao == SituacaoDoVinculoAtivo.Pendente);
    }

    [Fact(DisplayName = "Quando nenhum documento depende do vínculo, não se aplica a ninguém e nada guardado é lido")]
    public async Task Ler_NenhumDocumentoDepende_NaoSeAplica()
    {
        Guid chamada = Chamar(Publicar(SemVinculo()));

        (await LerAsync(chamada)).Value!.Values.Should().HaveCount(3).And.OnlyContain(static situacao => situacao == SituacaoDoVinculoAtivo.NaoSeAplica);

        _guardadas.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Vale a versão que a chamada fixou, ainda que a seguinte passe a pedir o documento")]
    public async Task Ler_VersaoSeguintePassaAPedir_ChamadaAntigaNaoMuda()
    {
        Guid chamada = Chamar(Publicar(SemVinculo()));
        Publicar(ComVinculo());

        (await LerAsync(chamada)).Value![Helena].Should().Be(SituacaoDoVinculoAtivo.NaoSeAplica);
    }

    [Fact(DisplayName = "A versão que não pode ser lida é falha, e não «não se aplica»")]
    public async Task Ler_VersaoIlegivel_Falha()
    {
        VersaoConfiguracao versao = Publicar(ComVinculo());
        Guid chamada = Chamar(versao);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("Versao.Ilegivel", "A versão não pôde ser lida.")));

        (await LerAsync(chamada)).IsFailure.Should().BeTrue();
    }

    [Fact(DisplayName = "A chamada que não está entre as publicadas interrompe como erro")]
    public async Task Ler_ChamadaDesconhecida_Interrompe()
    {
        Chamar(Publicar(ComVinculo()));
        Guid desconhecida = Guid.CreateVersion7();

        Func<Task> ler = () => LerAsync(desconhecida);

        await ler.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{desconhecida}*");
    }

    private Task<Result<IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo>>> LerAsync(Guid chamada) =>
        new VinculoDosConvocados(_chamadas, _processos, _codecs, _guardadas).LerAsync(_processoId, chamada, [Helena, Bruno, Leandro]);

    private static EnvelopeReidratado ComVinculo() => CenarioDaVerificacaoDoVinculo.VersaoComDocumentoQueDependeDoVinculo();

    private static EnvelopeReidratado SemVinculo() => CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario();

    private void Guardadas(int numero, params (Guid Inscricao, bool Possui)[] respostas) => _guardadas
        .ObterAsync(Arg.Is<ChamadaDaVerificacao>(c => c.Numero == numero), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
        .Returns(respostas.ToDictionary(static r => r.Inscricao, static r => new VinculoVerificado(r.Possui, Inicio)));

    private VersaoConfiguracao Publicar(EnvelopeReidratado lida)
    {
        DocumentoCongelado documento = new(Encoding.UTF8.GetBytes("{}"), "0.0.22", "canonical-json/sha256@v1", new string('a', 64));
        VersaoConfiguracao versao = _versoes.Count == 0
            ? VersaoConfiguracao.Abrir(_processoId, documento, Guid.CreateVersion7(), "conta-de-teste", Inicio.AddDays(-30))
            : VersaoConfiguracao.Suceder(_versoes[^1], documento, Guid.CreateVersion7(), "conta-de-teste", Inicio);
        _versoes.Add(versao);
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(lida));
        _processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns([.. _versoes]);
        return versao;
    }

    /// <summary>A chamada seguinte da fase do formulário, na versão dada.</summary>
    private Guid Chamar(VersaoConfiguracao versao)
    {
        ConfiguracaoPublicada configuracao = _codecs.Reidratar(versao).Value!.Configuracao;
        string fase = configuracao.Cronograma.CronogramaFases.Single(f => f.Id == configuracao.Coleta.Formularios[0].FaseId).Chave.Valor;
        Guid chamada = Guid.CreateVersion7();
        _publicadas.Add(new(chamada, _publicadas.Count + 1, fase, versao.Id, Inicio, Inicio, Inicio.AddDays(5), Excluida: false));
        _chamadas.DoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns([.. _publicadas]);
        return chamada;
    }
}
