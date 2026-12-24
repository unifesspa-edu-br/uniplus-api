namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As declarações de novo resultado que cada versão publicada do processo guarda: lidas de todas as versões, uma vez por
/// consulta ou envio, e nunca trocadas por "nenhum ciclo" quando a leitura falha.
/// </summary>
/// <remarks>
/// A ordem de registro vem do banco; os atos montados aqui ficam todos com a ordem zero, e o que se confere é a ligação
/// da declaração com o ato que criou a versão. Que a ordem lida decide o ciclo vigente é provado nos testes de integração
/// dos ciclos seguidos, com a ordem real gravada pelo banco.
/// </remarks>
public sealed class DeclaracoesDeCicloNovoDasVersoesTests
{
    private static readonly DateTimeOffset Agora = new(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IAtoDoProcessoRepository _atos = Substitute.For<IAtoDoProcessoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IdentidadeDoItemDoEdital _preliminar = UmItem();

    [Fact(DisplayName = "A versão 1 não tem o bloco da retificação e não declara nada")]
    public async Task LerAsync_VersaoSemBloco_NaoDeclaraNada()
    {
        VersaoConfiguracao primeira = Abrir();
        Versoes(primeira);
        Envelope(primeira, []);

        Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>> leitura = await Ler([]);

        leitura.IsSuccess.Should().BeTrue();
        leitura.Value.Should().BeEmpty();
    }

    [Fact(DisplayName = "A versão 2 que declara o item é lida junto do ato da retificação que a criou")]
    public async Task LerAsync_VersaoComCicloNovo_LigaAoAtoCriador()
    {
        (VersaoConfiguracao primeira, VersaoConfiguracao segunda) = Duas();
        AtoDoProcesso retificacao = AtoCriador(segunda);
        Envelope(primeira, []);
        Envelope(segunda, [_preliminar]);

        Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>> leitura = await Ler([retificacao]);

        leitura.Value.Should().ContainSingle().Which.Should().Be(new CicloNovoDeclaradoNaVersao(_preliminar, retificacao.OrdemDeRegistro));
    }

    [Fact(DisplayName = "A versão 3 que não declara o item não apaga a declaração da versão 2")]
    public async Task LerAsync_VersaoSeguinteSemDeclaracao_MantemADaAnterior()
    {
        (VersaoConfiguracao primeira, VersaoConfiguracao segunda) = Duas();
        VersaoConfiguracao terceira = Suceder(segunda);
        Versoes(primeira, segunda, terceira);
        Envelope(primeira, []);
        Envelope(segunda, [_preliminar]);
        Envelope(terceira, []);
        AtoDoProcesso publicacao = Publicacao();

        Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>> leitura = await Ler([publicacao, AtoCriador(segunda), AtoCriador(terceira)]);

        leitura.Value.Should().ContainSingle().Which.Item.Should().Be(_preliminar);
        CiclosDosItensDoEdital ciclos = new(CadeiasDosProdutosPrevistos.De([publicacao]), [.. leitura.Value!.Select(static d => d with { OrdemDeRegistroDoAtoDaRetificacao = 1 })]);
        ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_preliminar.Chave)).Should().Be(new CicloVigenteDoItem(2, null, publicacao));
    }

    [Fact(DisplayName = "A declaração é do item: o resultado publicado por chamada também passa ao ciclo seguinte")]
    public void CicloVigente_PublicacaoPorChamada_SegueADeclaracaoDoItem()
    {
        Guid chamadaId = Guid.CreateVersion7();
        AtoDoProcesso publicacao = NovoAto(Guid.CreateVersion7(), CenarioDaPublicacaoDoProdutoDoEdital.Materia,
            PublicacaoDoItemDoEdital.Original(_preliminar, 1, contexto: new ContextoDaPublicacao(chamadaId, Guid.CreateVersion7())));
        CiclosDosItensDoEdital ciclos = new(CadeiasDosProdutosPrevistos.De([publicacao]), [new(_preliminar, 1)]);
        OcorrenciaDaPublicacao daChamada = new(_preliminar.Chave, chamadaId, BancaId: null);

        ciclos.CicloVigenteDe(daChamada).Should().Be(new CicloVigenteDoItem(2, null, publicacao));
        ciclos.PublicacoesSubstituidasDe(daChamada).Should().Equal(publicacao);
    }

    [Fact(DisplayName = "Ato da retificação ausente do registro de atos falha em vez de virar nenhum ciclo")]
    public async Task LerAsync_AtoCriadorAusente_Falha()
    {
        (VersaoConfiguracao primeira, VersaoConfiguracao segunda) = Duas();
        Envelope(primeira, []);
        Envelope(segunda, [_preliminar]);

        Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>> leitura = await Ler([]);

        leitura.IsFailure.Should().BeTrue();
        leitura.Error!.Code.Should().Be(ErrosCodecEnvelope.EnvelopeIncoerenteComAVersao);
    }

    [Fact(DisplayName = "Envelope que não se lê falha em vez de virar nenhum ciclo")]
    public async Task LerAsync_EnvelopeIlegivel_Falha()
    {
        (VersaoConfiguracao primeira, VersaoConfiguracao segunda) = Duas();
        Envelope(primeira, []);
        _codecs.Reidratar(segunda).Returns(Result<EnvelopeReidratado>.Failure(new DomainError(ErrosCodecEnvelope.IntegridadeViolada, "Hash diferente.")));

        Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>> leitura = await Ler([AtoCriador(segunda)]);

        leitura.IsFailure.Should().BeTrue();
        leitura.Error!.Code.Should().Be(ErrosCodecEnvelope.IntegridadeViolada);
    }

    [Fact(DisplayName = "A declaração de uma versão posterior à vigente lida não vale")]
    public async Task LerAsync_VersaoPosteriorAVigente_NaoAbreCiclo()
    {
        (VersaoConfiguracao primeira, VersaoConfiguracao segunda) = Duas();
        VersaoConfiguracao terceira = Suceder(segunda);
        Versoes(primeira, segunda, terceira);
        Envelope(primeira, []);
        Envelope(segunda, []);
        Envelope(terceira, [_preliminar]);

        Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>> leitura = await Ler([AtoCriador(terceira)], numeroDaVersaoVigente: 2);

        leitura.IsSuccess.Should().BeTrue();
        leitura.Value.Should().BeEmpty();
        _codecs.DidNotReceive().Reidratar(terceira);
    }

    [Fact(DisplayName = "As versões são lidas antes dos atos: o ato da versão que confirma entre as duas leituras aparece na lista")]
    public async Task LerOsCiclos_LeAsVersoesAntesDosAtos()
    {
        (VersaoConfiguracao primeira, VersaoConfiguracao segunda) = Duas();
        Envelope(primeira, []);
        Envelope(segunda, [_preliminar]);
        List<string> leituras = [];
        _processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_ => RegistrarLeitura(leituras, "versoes", (IReadOnlyList<VersaoConfiguracao>)[primeira, segunda]));
        _atos.ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_ => RegistrarLeitura(leituras, "atos", (IReadOnlyList<AtoDoProcesso>)[AtoCriador(segunda)]));

        Result<CiclosDosItensDoEdital> ciclos = await new LeituraDosCiclosDosItens(_atos, Declaracoes()).LerAsync(_processoId, 2, CancellationToken.None);

        ciclos.IsSuccess.Should().BeTrue(ciclos.Error?.Message);
        leituras.Should().Equal("versoes", "atos");
    }

    private static T RegistrarLeitura<T>(List<string> leituras, string nome, T lido)
    {
        leituras.Add(nome);

        return lido;
    }

    [Fact(DisplayName = "Os atos e as versões são lidos uma só vez por leitura dos ciclos")]
    public async Task LerOsCiclos_LeAtosEVersoesUmaSoVez()
    {
        (VersaoConfiguracao primeira, VersaoConfiguracao segunda) = Duas();
        Envelope(primeira, []);
        Envelope(segunda, []);
        _atos.ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns([]);

        Result<CiclosDosItensDoEdital> ciclos = await new LeituraDosCiclosDosItens(_atos, Declaracoes()).LerAsync(_processoId, 2, CancellationToken.None);

        ciclos.IsSuccess.Should().BeTrue();
        await _atos.Received(1).ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>());
        await _processos.Received(1).ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>());
        _codecs.Received(1).Reidratar(primeira);
        _codecs.Received(1).Reidratar(segunda);
    }

    [Fact(DisplayName = "A leitura dos ciclos falha quando uma versão não se lê")]
    public async Task LerOsCiclos_VersaoIlegivel_Falha()
    {
        VersaoConfiguracao primeira = Abrir();
        Versoes(primeira);
        _codecs.Reidratar(primeira).Returns(Result<EnvelopeReidratado>.Failure(new DomainError(ErrosCodecEnvelope.EnvelopeMalformado, "Chave ausente.")));
        _atos.ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns([]);

        Result<CiclosDosItensDoEdital> ciclos = await new LeituraDosCiclosDosItens(_atos, Declaracoes()).LerAsync(_processoId, 2, CancellationToken.None);

        ciclos.Error!.Code.Should().Be(ErrosCodecEnvelope.EnvelopeMalformado);
    }

    private DeclaracoesDeCicloNovoDasVersoes Declaracoes() => new(_processos, _codecs);

    private async Task<Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>>> Ler(IReadOnlyList<AtoDoProcesso> atos, int numeroDaVersaoVigente = 2)
    {
        Result<IReadOnlyList<DeclaracaoLidaDaVersao>> lidas = await Declaracoes().LerAsync(_processoId, numeroDaVersaoVigente, CancellationToken.None);

        return lidas.IsFailure
            ? Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>>.Failure(lidas.Error!)
            : DeclaracoesDeCicloNovoDasVersoes.Ligar(lidas.Value!, atos);
    }

    private (VersaoConfiguracao Primeira, VersaoConfiguracao Segunda) Duas()
    {
        VersaoConfiguracao primeira = Abrir();
        VersaoConfiguracao segunda = Suceder(primeira);
        Versoes(primeira, segunda);

        return (primeira, segunda);
    }

    private void Versoes(params VersaoConfiguracao[] versoes) =>
        _processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns(versoes);

    private void Envelope(VersaoConfiguracao versao, IReadOnlyList<IdentidadeDoItemDoEdital> ciclosNovos)
    {
        EnvelopeReidratado basico = ApoioDaListaDeInscricoes.EnvelopeComOfertas();
        RetificacaoDoEdital? retificacao = versao.NumeroVersao == 1 ? null : new RetificacaoDoEdital(Guid.CreateVersion7(), "Correção do prazo", ciclosNovos);

        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new EnvelopeReidratado(
            basico.Configuracao, basico.Dados, basico.HashDocumento, basico.FusoHorario, retificacao, conformidade: null, basico.DadosDeCatalogo)));
    }

    private VersaoConfiguracao Abrir() =>
        VersaoConfiguracao.Abrir(_processoId, Documento(), Guid.CreateVersion7(), "conta-1", Agora);

    private static VersaoConfiguracao Suceder(VersaoConfiguracao anterior) =>
        VersaoConfiguracao.Suceder(anterior, Documento(), Guid.CreateVersion7(), "conta-1", Agora.AddDays(1));

    private static DocumentoCongelado Documento() => new([1], "0.0.22", "canonical-json/sha256@v1", new string('a', 64));

    private AtoDoProcesso AtoCriador(VersaoConfiguracao versao) => NovoAto(versao.AtoCriadorId, "EDITAL_RETIFICACAO", publicacaoDoItem: null);

    private AtoDoProcesso Publicacao() =>
        NovoAto(Guid.CreateVersion7(), CenarioDaPublicacaoDoProdutoDoEdital.Materia, PublicacaoDoItemDoEdital.Original(_preliminar, 1));

    private AtoDoProcesso NovoAto(Guid atoId, string tipo, PublicacaoDoItemDoEdital? publicacaoDoItem) =>
        AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                atoId, _processoId, tipo, "Ato do processo", "1/2027", new DateOnly(2027, 1, 20), "Diretor do CEPS", "ceps",
                "psm-medicina-2027", Guid.CreateVersion7(), [], PublicacaoDoItem: publicacaoDoItem),
            Agora).Value!;

    private static IdentidadeDoItemDoEdital UmItem()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(CenarioDaPublicacaoDoProdutoDoEdital.Materia, PapelDaPublicacaoPrevista.Preliminar);

        return IdentidadeDoItemDoEdital.DaFase(CenarioDaPublicacaoDoProdutoDoEdital.Fase("HOMOLOGACAO_INSCRICOES", 1, preliminar), preliminar);
    }
}
