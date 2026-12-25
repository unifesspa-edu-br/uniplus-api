namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>A banca abre exatamente os arquivos que o cadastro aberto mostra, com o acesso registrado antes de ler os documentos.</summary>
public sealed class ObterAcessoAoArquivoDaAvaliacaoQueryHandlerTests
{
    private const string Endereco = "https://armazenamento.exemplo/leitura?assinatura=ficticia";
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    private readonly CenarioDaConsultaDosCadastros _cenario = Cenario(DeQuemAvalia);

    [Fact(DisplayName = "O arquivo que o cadastro mostra abre por 300 segundos, com o rótulo do cadastro como nome, e a resposta só traz endereço e validade")]
    public async Task ArquivoMostrado_Abre()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroRecebido cadastro = Receber(regra);
        ArquivoDaApresentacao arquivo = Entregar(regra, SituacaoDoArquivoDoCandidato.Recusado, SituacaoDoArquivoDoCandidato.Verificado)[1];

        AcessoArquivoDoCandidatoDto acesso = (await AbrirAsync(cadastro, arquivo)).Value!;

        acesso.Should().Be(new AcessoArquivoDoCandidatoDto(new Uri(Endereco), new DateTimeOffset(2027, 2, 2, 12, 5, 0, TimeSpan.Zero)));
        JsonSerializer.SerializeToElement(acesso, JsonSerializerOptions.Web).EnumerateObject().Select(static campo => campo.Name).Should().Equal("url", "expiraEm");
        await _cenario.Armazenamento.Received(1).GerarUrlLeituraAsync(
            arquivo.ChaveDefinitiva!, "Arquivo 2.pdf", TimeSpan.FromSeconds(300), Arg.Any<CancellationToken>());
        await _cenario.Armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeVisualizacaoAsync(default!, default!, default!, default, default);
    }

    [Fact(DisplayName = "Para ver, o endereço é emitido com o tipo do arquivo verificado, e não é emitido o de baixar")]
    public async Task ArquivoMostrado_ParaVer_EmiteComOTipoDoArquivo()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroRecebido cadastro = Receber(regra);
        ArquivoDaApresentacao arquivo = Entregar(regra).Single();

        AcessoArquivoDoCandidatoDto acesso = (await _cenario.AbrirArquivoAsync(
            cadastro.Avaliacao.Id, arquivo.Id, forma: FormaDeEntregaDoArquivo.ParaVer)).Value!;

        acesso.Url.Should().Be(new Uri(Endereco));
        await _cenario.Armazenamento.Received(1).GerarUrlDeVisualizacaoAsync(
            arquivo.ChaveDefinitiva!, "Arquivo 1.pdf", "application/pdf", TimeSpan.FromSeconds(300), Arg.Any<CancellationToken>());
        await _cenario.Armazenamento.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }

    [Fact(DisplayName = "O acesso é registrado antes de ler os documentos do cadastro e de emitir o endereço")]
    public async Task ArquivoMostrado_RegistraAntesDeLerEDeEmitir()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroRecebido cadastro = Receber(regra);
        ArquivoDaApresentacao arquivo = Entregar(regra).Single();
        List<string> ordem = [];
        _cenario.Verificador.WhenForAnyArgs(v => v.RegistrarParaCadaAsync(default!, default!, default!, default, default)).Do(chamada => ordem.Add(chamada.Arg<string>()));
        _cenario.Envios.WhenForAnyArgs(e => e.ListarAsync(default!, default)).Do(_ => ordem.Add("envios"));
        _cenario.Envios.WhenForAnyArgs(e => e.ListarDocumentosAsync(default!, default!, default)).Do(_ => ordem.Add("documentos"));
        _cenario.Armazenamento.WhenForAnyArgs(a => a.GerarUrlLeituraAsync(default!, default!, default, default)).Do(_ => ordem.Add("endereço"));

        await AbrirAsync(cadastro, arquivo);

        ordem.Should().Equal(ResourceTiposSelecao.DocumentoDaInscricao, ResourceTiposSelecao.AvaliacaoDaInscricao, "envios", "documentos", "endereço");
        await ConferirRegistroDoArquivoAsync(1, arquivo.Id);
    }

    [Fact(DisplayName = "A falha do registro interrompe a abertura sem ler os documentos nem emitir endereço")]
    public async Task FalhaDoRegistro_NaoLeNemEmite()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroRecebido cadastro = Receber(regra);
        ArquivoDaApresentacao arquivo = Entregar(regra).Single();
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("registro"));

        await FluentActions.Awaiting(() => AbrirAsync(cadastro, arquivo)).Should().ThrowAsync<InvalidOperationException>().WithMessage("registro");

        _cenario.Envios.ReceivedCalls().Should().BeEmpty();
        _cenario.Armazenamento.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "O que não é arquivo enviado da etapa nesta inscrição recebe a mesma recusa, sem registro nem leitura dos documentos")]
    [InlineData("inexistente")]
    [InlineData("de outra inscrição")]
    [InlineData("acrescentado sem enviar")]
    [InlineData("de outra etapa")]
    public async Task ArquivoQueNaoSeAbre_MesmaRecusaSemRegistro(string qual)
    {
        (CadastroRecebido cadastro, Guid arquivo) = ReceberComArquivo(qual);

        Result<AcessoArquivoDoCandidatoDto> resultado = await _cenario.AbrirArquivoAsync(cadastro.Avaliacao.Id, arquivo);

        ConferirArquivoNaoEncontrado(resultado);
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        _cenario.Envios.ReceivedCalls().Should().BeEmpty();
    }

    private (CadastroRecebido Cadastro, Guid ArquivoId) ReceberComArquivo(string qual)
    {
        RegraDeComprovacao daEtapa = DaEtapa();
        RegraDeComprovacao deOutraEtapa = Exigir(Guid.CreateVersion7(), ClassificacaoDeProtecao.Pessoal);
        return (Receber(daEtapa, deOutraEtapa), qual switch
        {
            "de outra inscrição" => DeOutraInscricao(daEtapa),
            "acrescentado sem enviar" => _cenario.Documentos.AcrescentarSemEnviar(daEtapa.DocumentoExigido!).Id,
            "de outra etapa" => Entregar(deOutraEtapa).Single().Id,
            _ => Guid.CreateVersion7(),
        });
    }

    [Theory(DisplayName = "O arquivo ainda em verificação ou recusado, que o cadastro não mostra, recebe a recusa do inexistente")]
    [InlineData(SituacaoDoArquivoDoCandidato.EmVerificacao)]
    [InlineData(SituacaoDoArquivoDoCandidato.Recusado)]
    public async Task ArquivoNaoVerificado_RecusaComoInexistente(SituacaoDoArquivoDoCandidato situacao)
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroRecebido cadastro = Receber(regra);
        ArquivoDaApresentacao arquivo = Entregar(regra, SituacaoDoArquivoDoCandidato.Verificado, situacao)[1];

        ConferirArquivoNaoEncontrado(await AbrirAsync(cadastro, arquivo));
    }

    [Fact(DisplayName = "Sem saber se a pessoa passa pela etapa, o cadastro indica o documento sem acesso, e o arquivo não abre")]
    public async Task PublicoIndefinido_NaoAbre()
    {
        CenarioDaConsultaDosCadastros cenario = Preparar(
            new(ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.RendaDeclarada, Operador.Igual, "BAIXA"), DeQuemAvalia));
        RegraDeComprovacao regra = Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        cenario.Exigencias.Add(regra);
        Guid cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao).Avaliacao.Id;
        Guid arquivo = cenario.Documentos.Entregar(cenario.EnvioDaInscricao, regra.DocumentoExigido!, membro: null).Single().Id;

        Result<AcessoArquivoDoCandidatoDto> resultado = await cenario.AbrirArquivoAsync(cadastro, arquivo);

        (await cenario.AbrirAsync(cadastro)).Value!.Itens.Single().Situacao.Codigo.Should().Be("ENTREGUE_SEM_ACESSO");
        resultado.Error.Should().Be(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        cenario.Armazenamento.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Todo arquivo que o cadastro mostra abre, inclusive o da exigência que ainda não se sabe se vale e o enviado em exigência de outra etapa")]
    public async Task TodosOsArquivosDoCadastro_Abrem()
    {
        RegraDeComprovacao indefinida = DaEtapa((CenarioDosDadosAnalisados.RendaDeclarada, "BAIXA"));
        RegraDeComprovacao deOutraEtapa = Exigir(Guid.CreateVersion7(), ClassificacaoDeProtecao.Sensivel);
        RegraDeComprovacao queUsaODaOutra = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoExigidoDeTeste.Novo()
            .NaEtapa(_cenario.Etapa.Id).ComOArquivoDe(deOutraEtapa.DocumentoExigido!).Criar().Value!, 0).Value!;
        CadastroRecebido cadastro = Receber(indefinida, deOutraEtapa, queUsaODaOutra);
        Guid[] entregues = [.. Entregar(indefinida).Concat(Entregar(deOutraEtapa)).Select(static arquivo => arquivo.Id)];

        ItemDoCadastroDto[] itens = [.. (await _cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.Itens];

        itens.SelectMany(static item => item.Arquivos!).Select(static arquivo => arquivo.ArquivoId).Should().Equal(entregues);
        foreach (Guid arquivo in entregues)
        {
            (await _cenario.AbrirArquivoAsync(cadastro.Avaliacao.Id, arquivo)).IsSuccess.Should().BeTrue();
        }
    }

    [Fact(DisplayName = "O cadastro disponível só abre para quem conduz, e o arquivo dele também")]
    public async Task CadastroDisponivel_SoQuemConduzAbreOArquivo()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroRecebido disponivel = Receber(com: null, regra);
        ArquivoDaApresentacao arquivo = Entregar(regra).Single();
        CenarioDaConsultaDosCadastros conducao = Cenario([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        RegraDeComprovacao daConducao = Exigir(conducao.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        conducao.Exigencias.Add(daConducao);
        Guid cadastro = conducao.Receber(conducao.Publicar()).Avaliacao.Id;
        Guid doCadastro = conducao.Documentos.Entregar(conducao.EnvioDaInscricao, daConducao.DocumentoExigido!, membro: null).Single().Id;

        (await conducao.AbrirArquivoAsync(cadastro, doCadastro)).IsSuccess.Should().BeTrue();
        await ConferirRecusaDoCadastroAsync(await AbrirAsync(disponivel, arquivo), AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    [Fact(DisplayName = "Sem a permissão de consultar a avaliação, a resposta é a do cadastro inexistente, e nada da inscrição é lido")]
    public async Task SemConsultarAAvaliacao_RespondeComoCadastroInexistente()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario([PermissaoSelecao.AvaliacoesAvaliar]);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);

        Result<AcessoArquivoDoCandidatoDto> semAcesso = await cenario.AbrirArquivoAsync(cadastro.Avaliacao.Id, Guid.CreateVersion7());
        Result<AcessoArquivoDoCandidatoDto> inexistente = await cenario.AbrirArquivoAsync(Guid.CreateVersion7(), Guid.CreateVersion7());

        semAcesso.Error.Should().Be(AvaliacaoDaConvocacaoErrors.NaoEncontrada()).And.Be(inexistente.Error);
        cenario.Documentos.Repositorio.ReceivedCalls().Should().BeEmpty();
        cenario.Envios.ReceivedCalls().Should().BeEmpty();
        cenario.Armazenamento.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem deixou de estar designado recebe a recusa do processo inexistente, sem procurar o cadastro")]
    public async Task SemDesignacao_RespondeComoProcessoInexistente()
    {
        _cenario.Designacao = null;

        Result<AcessoArquivoDoCandidatoDto> resultado = await _cenario.AbrirArquivoAsync(Guid.CreateVersion7(), Guid.CreateVersion7());

        await ConferirRecusaDoCadastroAsync(resultado, AcessoAoProcesso.NaoEncontrado());
        await _cenario.Reader.DidNotReceiveWithAnyArgs().ObterAsync(default!, default, default);
    }

    [Theory(DisplayName = "O log diz quem abriu, qual arquivo e a forma pedida, sem o endereço, o nome, a chave nem o resumo do conteúdo")]
    [InlineData(FormaDeEntregaDoArquivo.ParaBaixar)]
    [InlineData(FormaDeEntregaDoArquivo.ParaVer)]
    public async Task Log_SemEnderecoNomeChaveNemResumo(FormaDeEntregaDoArquivo forma)
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroRecebido cadastro = Receber(regra);
        ArquivoDaApresentacao arquivo = Entregar(regra).Single();
        LoggerCapturadoDeTeste<ObterAcessoAoArquivoDaAvaliacaoQuery> log = new();

        await _cenario.AbrirArquivoAsync(cadastro.Avaliacao.Id, arquivo.Id, log, forma);

        log.Registros.Should().ContainSingle().Which.Mensagem.Should()
            .Contain(arquivo.Id.ToString()).And.Contain(CenarioDaConsultaDosCadastros.Pessoa.ContaId).And.EndWith($"na forma {forma}")
            .And.NotContain("https").And.NotContain("Arquivo 1").And.NotContain(arquivo.ChaveDefinitiva!).And.NotContain(arquivo.HashSha256!);
    }

    private static CenarioDaConsultaDosCadastros Cenario(PermissaoSelecao[] permissoes) => Preparar(new(permissoes));

    private static CenarioDaConsultaDosCadastros Preparar(CenarioDaConsultaDosCadastros cenario)
    {
        cenario.Armazenamento.GerarUrlLeituraAsync(default!, default!, default, default).ReturnsForAnyArgs(Endereco);
        cenario.Armazenamento.GerarUrlDeVisualizacaoAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(Endereco);
        return cenario;
    }

    private RegraDeComprovacao DaEtapa(params (string Dado, object Valor)[] alternativas) =>
        Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, alternativas);

    private CadastroRecebido Receber(params RegraDeComprovacao[] exigencias) => Receber(_cenario.Designacao, exigencias);

    private CadastroRecebido Receber(DesignacaoNaBanca? com, params RegraDeComprovacao[] exigencias)
    {
        _cenario.Exigencias.AddRange(exigencias);
        return _cenario.Receber(_cenario.Publicar(), com);
    }

    private ArquivoDaApresentacao[] Entregar(RegraDeComprovacao regra, params SituacaoDoArquivoDoCandidato[] situacoes) =>
        _cenario.Documentos.Entregar(_cenario.EnvioDaInscricao, regra.DocumentoExigido!, membro: null, situacoes);

    // O arquivo e o documento da outra inscrição existem e são da mesma exigência: só a inscrição os diferencia.
    private Guid DeOutraInscricao(RegraDeComprovacao regra)
    {
        DocumentosEntreguesDeTeste outra = new(Guid.CreateVersion7());
        ArquivoDaApresentacao arquivo = outra.Entregar(Guid.CreateVersion7(), regra.DocumentoExigido!, membro: null).Single();
        _cenario.Documentos.Repositorio.ObterArquivoAsync(arquivo.Id, Arg.Any<CancellationToken>()).Returns(arquivo);
        _cenario.Documentos.Repositorio.ObterApresentacaoAsync(arquivo.ApresentacaoId!.Value, Arg.Any<CancellationToken>())
            .Returns(_ => outra.Repositorio.ObterApresentacaoAsync(arquivo.ApresentacaoId!.Value, CancellationToken.None));
        return arquivo.Id;
    }

    private Task<Result<AcessoArquivoDoCandidatoDto>> AbrirAsync(CadastroRecebido cadastro, ArquivoDaApresentacao arquivo) =>
        _cenario.AbrirArquivoAsync(cadastro.Avaliacao.Id, arquivo.Id);

    private void ConferirArquivoNaoEncontrado(Result<AcessoArquivoDoCandidatoDto> resultado)
    {
        resultado.Error.Should().Be(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        _cenario.Armazenamento.ReceivedCalls().Should().BeEmpty();
    }

    private async Task ConferirRecusaDoCadastroAsync(Result<AcessoArquivoDoCandidatoDto> resultado, DomainError esperado)
    {
        resultado.Error.Should().Be(esperado);
        _cenario.Documentos.Repositorio.ReceivedCalls().Should().BeEmpty();
        _cenario.Armazenamento.ReceivedCalls().Should().BeEmpty();
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    private Task ConferirRegistroDoArquivoAsync(int vezes, Guid arquivoId)
    {
        string avaliar = PermissaoSelecao.AvaliacoesAvaliar.Codigo;
        return _cenario.Verificador.Received(vezes).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(decisao => decisao.Requisito.Permissao == avaliar), ResourceTiposSelecao.DocumentoDaInscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == arquivoId), false, Arg.Any<CancellationToken>());
    }
}
