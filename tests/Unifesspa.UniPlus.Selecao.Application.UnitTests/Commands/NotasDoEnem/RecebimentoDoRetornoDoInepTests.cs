namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using System.Security.Cryptography;
using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

/// <summary>
/// A importação do retorno do INEP: o arquivo é conferido antes de qualquer trava ou gravação, o
/// índice cego é calculado fora da trava do processo, e reimportar o arquivo do lote vigente não cria
/// outro lote.
/// </summary>
public sealed class RecebimentoDoRetornoDoInepTests
{
    private const string Edicao = "2025";
    private static readonly DateTimeOffset Agora = CenarioDoEnemDeTeste.DepoisDoEncerramento;
    private static readonly DateTimeOffset DepoisDaFase = Agora.AddDays(31);
    private Guid _envioId;
    private static readonly IReadOnlyList<PersonasDeTeste.PessoaFicticia> Pessoas = PersonasDeTeste.Candidatas;

    private readonly CenarioDoEnemDeTeste _cenario = new(Edicao);
    private readonly IInscritosDaEdicaoDoEnem _inscritos = Substitute.For<IInscritosDaEdicaoDoEnem>();
    private readonly IGeracaoDeEnvioAoInepRepository _geracoes = Substitute.For<IGeracaoDeEnvioAoInepRepository>();
    private readonly IIndiceCegoDoCpf _indices = Substitute.For<IIndiceCegoDoCpf>();
    private readonly ILoteDeNotasDoEnemRepository _lotes = Substitute.For<ILoteDeNotasDoEnemRepository>();
    private readonly IRecebimentoDeParteDoEnvioRepository _recebimentos = Substitute.For<IRecebimentoDeParteDoEnvioRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();

    public RecebimentoDoRetornoDoInepTests()
    {
        _usuario.UserId.Returns("conta-admin");
        _indices.CalcularAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyDictionary<string, IndiceCegoDoCpf>)chamada.Arg<IReadOnlyCollection<string>>()
                .ToDictionary(c => c, Indice));
        _lotes.ObterInscritosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, InscritoDoLote>());
        InscritosDaEdicao(0, 1);
        ConfigurarEnvio();
    }

    private void ConfigurarEnvio()
    {
        Guid[] ids = [.. Pessoas.Select(_ => Guid.NewGuid()).Order()];
        GeracaoDeEnvioAoInep envio = GeracaoDeEnvioAoInep.Registrar(
            new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao), OrigemDoAtoDeTeste.Nova(), "envio", "v1", new string('a', 64),
            new("teste", null, DateTimeOffset.UtcNow), ids);
        _envioId = envio.Id;
        _geracoes.ObterIdDoEnvioAtualAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, Arg.Any<CancellationToken>()).Returns(_envioId);
        _geracoes.ObterAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, _envioId, Arg.Any<CancellationToken>()).Returns(envio);
        _inscritos.ListarIndicesDasInscricoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([.. Pessoas.Select(p => Indice(p.Cpf))]);
    }

    private static IndiceCegoDoCpf Indice(string cpf) => IndiceCegoDoCpf.De(Encoding.UTF8.GetBytes($"indice:{cpf}"));

    private void InscritosDaEdicao(params int[] pessoas) =>
        _inscritos.ListarAsync(_cenario.ProcessoId, Edicao, Arg.Any<CancellationToken>())
            .Returns([.. pessoas.Select(i => new InscritoDaEdicao(
                Guid.CreateVersion7(), Indice(Pessoas[i].Cpf), [_cenario.OfertaTecnologica, _cenario.OfertaHumanistica]))]);

    private Task<Result<ImportacaoDeNotasDto>> Importar(
        byte[] conteudo, string leiaute = "INEP_ENEM_RETORNO", DateTimeOffset? agora = null) =>
        Importar(
            Comando(conteudo) with { LeiauteCodigo = leiaute },
            agora ?? CenarioDoEnemDeTeste.DepoisDoEncerramento);

    private Task<Result<ImportacaoDeNotasDto>> Importar(ImportarNotasDoEnemCommand command, DateTimeOffset agora, DateTimeOffset? agoraNoRecebimento = null)
    {
        ResolvedorDoEscopoDeNotasDoEnem escopos = _cenario.Escopos(agora);
        RelogioFixo relogio = new(agora);
        ResolvedorFusoDeTeste fuso = new();
        LeitorDoEstadoDoRetornoNaParte leitorDoEstado = new(_lotes, _recebimentos, _geracoes, _cenario.Preliminar());
        PreparacaoDaImportacaoDeNotas preparacao = new(escopos, _indices, fuso, relogio, new(_geracoes), _inscritos, leitorDoEstado);
        ImportacaoDasNotasDoEnem importacao = new(_lotes, _inscritos, _usuario);
        RegistroDoRecebimentoDoRetorno registro = new(_recebimentos, _usuario, NullLogger<RecebimentoDoRetornoDoInep>.Instance, new RelogioFixo(agoraNoRecebimento ?? agora));
        RecebimentoDoRetornoDoInep recebimento = new(importacao, leitorDoEstado, escopos, fuso, registro);
        return ImportarNotasDoEnemCommandHandler.Handle(command, preparacao, recebimento, _cenario.Processos, _unitOfWork, registro, CancellationToken.None);
    }

    private static byte[] Arquivo(params int[] pessoas) => Bytes([.. pessoas.Select(i => Linha(Pessoas[i], i + 1))]);

    [Theory]
    [InlineData(0, true)]
    [InlineData(31, false)]
    public async Task Importar_PeriodoConferidoNoRecebimento_AceitaSomenteDentro(int dias, bool aceito)
    {
        Result<ImportacaoDeNotasDto> resultado = await Importar(Comando(Arquivo(0)), CenarioDoEnemDeTeste.DepoisDoEncerramento,
            CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(dias));
        resultado.IsSuccess.Should().Be(aceito);
        if (!aceito) resultado.Errors.Select(erro => erro.Error.Code).Should().Contain(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase);
        if (!aceito) await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Importar_ArquivoNovoDepoisDoPreliminarDaClassificacao_RecusaSemGravar()
    {
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);

        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0));

        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.ArquivoDepoisDaPublicacao);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _recebimentos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Importar_MesmoArquivoDepoisDoPreliminarDaClassificacao_AceitaSemNovoLote(bool jaRecebidoNaParte)
    {
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);
        byte[] arquivo = Arquivo(0);
        LoteDeNotasDoEnem lote = JaImportado(arquivo);
        if (jaRecebidoNaParte)
        {
            _recebimentos.ObterAsync(_envioId, 1, lote.Id, Arg.Any<CancellationToken>())
                .Returns(RecebimentoDeParteDoEnvio.Registrar(_envioId, 1, lote.Id, new("teste", null, DateTimeOffset.UtcNow)));
        }

        Result<ImportacaoDeNotasDto> resultado = await Importar(arquivo);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Id.Should().Be(lote.Id);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Fact]
    public async Task Importar_SoODefinitivoDaClassificacaoPublicado_AceitaArquivoNovo()
    {
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Definitivo);

        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact]
    public async Task Importar_ArquivoNovoForaDoPeriodoDepoisDoPreliminar_AcumulaNaOrdem()
    {
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);
        ImportarNotasDoEnemCommand command = new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao,
            _cenario.AtoAutorizado(), "INEP_ENEM_RETORNO", "v1", Arquivo(0), new(_envioId.ToString(), "1"));
        _geracoes.ObterIdDoEnvioAtualAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, Arg.Any<CancellationToken>()).Returns(Guid.CreateVersion7());

        Result<ImportacaoDeNotasDto> resultado = await Importar(command, CenarioDoEnemDeTeste.DepoisDoEncerramento,
            CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31));

        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase,
            NotasDoEnemErrorCodes.RetornoDeEnvioSuperado, NotasDoEnemErrorCodes.ArquivoDepoisDaPublicacao);
    }

    [Fact]
    public async Task Importar_ArquivoNovoComPeriodoJaEncerradoDepoisDoPreliminar_SomaAsDuasRecusas()
    {
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);

        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0), agora: CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31));

        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(
            NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.ArquivoDepoisDaPublicacao);
    }

    [Fact]
    public async Task Importar_ArquivoJaImportadoComPeriodoEncerradoDepoisDoPreliminar_RecusaSoOPeriodo()
    {
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);
        byte[] arquivo = Arquivo(0);
        JaImportado(arquivo);

        Result<ImportacaoDeNotasDto> resultado = await Importar(arquivo, agora: CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(31));

        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.ForaDoPeriodoDaFase);
    }

    [Fact]
    public async Task Importar_LeiauteInexistenteDepoisDoPreliminar_SomaAsDuasRecusas()
    {
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);

        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0), leiaute: "invalido");

        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(
            NotasDoEnemErrorCodes.LeiauteIndisponivel, NotasDoEnemErrorCodes.ArquivoDepoisDaPublicacao);
    }

    [Fact]
    public async Task Importar_ArquivoQueNaoSeLeDepoisDoPreliminar_NaoSomaARecusaDaPublicacao()
    {
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);

        Result<ImportacaoDeNotasDto> resultado = await Importar([]);

        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.ArquivoVazio);
    }

    private LoteDeNotasDoEnem JaImportado(byte[] arquivo)
    {
        LoteDeNotasDoEnem lote = LoteComHash(Convert.ToHexStringLower(SHA256.HashData(arquivo)), _cenario.ProcessoId, _cenario.EtapaDoEnem.Id);
        _lotes.ObterImportacaoDoMesmoArquivoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, lote.ArquivoHash, Arg.Any<CancellationToken>()).Returns(lote);
        return lote;
    }

    private LoteDeNotasDoEnem LoteComHash(string hash, Guid processo, Guid etapa, Guid? versao = null) =>
        LoteDeNotasDoEnem.Registrar(
            new(processo, etapa, Edicao), new("INEP_ENEM_RETORNO", "v1", new string('a', 64), hash), new("sub", null, CenarioDoEnemDeTeste.DepoisDoEncerramento), 0,
            versao ?? _cenario.VersaoId, new ResultadoDoCruzamento([], [], []), new([], []));

    [Fact]
    public async Task Importar_ArquivoJaImportado_RegistraSomenteRecebimento()
    {
        byte[] arquivo = Arquivo(0);
        LoteDeNotasDoEnem lote = LoteComHash(ResumoSha256.DoConteudo(arquivo).Valor, _cenario.ProcessoId, _cenario.EtapaDoEnem.Id);
        _lotes.ObterImportacaoDoMesmoArquivoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, lote.ArquivoHash, Arg.Any<CancellationToken>()).Returns(lote);
        Result<ImportacaoDeNotasDto> resultado = await Importar(arquivo);
        resultado.Value!.Recebimento.Registrado.Should().BeTrue();
        resultado.Value.Id.Should().Be(lote.Id);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _inscritos.DidNotReceiveWithAnyArgs().ListarAsync(default, default!, default);
        await _recebimentos.Received(1).AdicionarAsync(Arg.Any<RecebimentoDeParteDoEnvio>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Importar_EnvioSuperadoSemRecebimento_Recusa(bool loteExistente)
    {
        byte[] arquivo = Arquivo(0);
        if (loteExistente)
        {
            LoteDeNotasDoEnem lote = LoteComHash(ResumoSha256.DoConteudo(arquivo).Valor, _cenario.ProcessoId, _cenario.EtapaDoEnem.Id);
            _lotes.ObterImportacaoDoMesmoArquivoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, lote.ArquivoHash, Arg.Any<CancellationToken>()).Returns(lote);
        }
        SubstituirOEnvio();
        Result<ImportacaoDeNotasDto> resultado = await Importar(arquivo);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.RetornoDeEnvioSuperado);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await _recebimentos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Importar_JaRecebido_NaoGrava(bool atual)
    {
        byte[] arquivo = Arquivo(0);
        LoteDeNotasDoEnem lote = LoteComHash(ResumoSha256.DoConteudo(arquivo).Valor, _cenario.ProcessoId, _cenario.EtapaDoEnem.Id);
        RecebimentoDeParteDoEnvio recebimento = RecebimentoDeParteDoEnvio.Registrar(_envioId, 1, lote.Id, new("teste", null, DateTimeOffset.UtcNow));
        _lotes.ObterImportacaoDoMesmoArquivoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, lote.ArquivoHash, Arg.Any<CancellationToken>()).Returns(lote);
        _recebimentos.ObterAsync(_envioId, 1, lote.Id, Arg.Any<CancellationToken>()).Returns(recebimento);
        if (!atual) SubstituirOEnvio();
        Result<ImportacaoDeNotasDto> resultado = await Importar(arquivo);
        resultado.Value!.Recebimento.Id.Should().Be(recebimento.Id);
        resultado.Value.Recebimento.Registrado.Should().BeFalse();
        resultado.Value.Recebimento.DoUltimoEnvio.Should().Be(atual);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await _recebimentos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Importar_Prorrogacao_ConsideraEnvioAtual(bool envioAtual)
    {
        DateTimeOffset novoFim = DivulgacaoDeTeste.FimDoPeriodo.AddDays(7);
        _cenario.ProrrogarInscricoesAte(novoFim);
        if (!envioAtual) SubstituirOEnvio();
        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0), agora: novoFim.AddDays(1));
        resultado.IsSuccess.Should().Be(envioAtual);
        if (!envioAtual) resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.RetornoDeEnvioSuperado);
    }

    [Fact]
    public async Task Importar_ProrrogacaoNaTravaEEnvioSuperado_AcumulaRecusas()
    {
        _cenario.Processos.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _cenario.ProrrogarInscricoesAte(DivulgacaoDeTeste.FimDoPeriodo.AddDays(7));
            return Task.CompletedTask;
        });
        SubstituirOEnvio();
        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0));
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.InscricoesEmAndamento, NotasDoEnemErrorCodes.RetornoDeEnvioSuperado);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Importar_LoteNovo_AutoriaDoRecebimentoIgualAoLote()
    {
        LoteDeNotasDoEnem? lote = null;
        RecebimentoDeParteDoEnvio? recebimento = null;
        await _lotes.AdicionarAsync(Arg.Do<LoteDeNotasDoEnem>(valor => lote = valor), Arg.Any<CancellationToken>());
        await _recebimentos.AdicionarAsync(Arg.Do<RecebimentoDeParteDoEnvio>(valor => recebimento = valor), Arg.Any<CancellationToken>());
        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0));
        resultado.Value!.Recebimento.Registrado.Should().BeTrue();
        recebimento!.RecebidoPor.Should().Be(lote!.ImportadoPor);
        recebimento.RecebidoPorNome.Should().Be(lote.ImportadoPorNome);
        recebimento.RecebidoEm.Should().Be(lote.ImportadoEm);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Fora do período da fase, a resposta traz também o envio substituído")]
    public async Task EnvioSubstituido_ForaDoPeriodo_VemJunto()
    {
        SubstituirOEnvio();

        (await CodigosAsync(Comando(Arquivo(0)), DepoisDaFase)).Should().Equal(
            NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.RetornoDeEnvioSuperado);
    }

    [Fact(DisplayName = "Com as inscrições em andamento, a resposta traz também o envio substituído")]
    public async Task EnvioSubstituido_InscricoesEmAndamento_VemJunto()
    {
        SubstituirOEnvio();
        _cenario.ProrrogarInscricoesAte(Agora.AddDays(1));

        (await CodigosAsync(Comando(Arquivo(0)), Agora)).Should().Equal(
            NotasDoEnemErrorCodes.InscricoesEmAndamento, NotasDoEnemErrorCodes.RetornoDeEnvioSuperado);
    }

    [Fact(DisplayName = "Com o leiaute indisponível, a resposta traz também o envio substituído")]
    public async Task EnvioSubstituido_LeiauteIndisponivel_VemJunto()
    {
        SubstituirOEnvio();

        (await CodigosAsync(Comando(Arquivo(0)) with { LeiauteCodigo = "invalido" }, Agora)).Should().Equal(
            NotasDoEnemErrorCodes.LeiauteIndisponivel, NotasDoEnemErrorCodes.RetornoDeEnvioSuperado);
    }

    [Fact(DisplayName = "Com arquivo que não corresponde à parte, a resposta traz também o envio substituído")]
    public async Task EnvioSubstituido_ArquivoDeOutraParte_VemJunto()
    {
        SubstituirOEnvio();
        _inscritos.ListarIndicesDasInscricoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([Indice(Pessoas[1].Cpf)]);

        (await CodigosAsync(Comando(Arquivo(0)), Agora)).Should().Equal(
            NotasDoEnemErrorCodes.RetornoNaoCorrespondeAParte, NotasDoEnemErrorCodes.RetornoDeEnvioSuperado);
    }

    [Fact(DisplayName = "Com várias recusas, o envio substituído é a última")]
    public async Task EnvioSubstituido_VariasRecusas_VemPorUltimo()
    {
        SubstituirOEnvio();
        _cenario.ProrrogarInscricoesAte(DepoisDaFase.AddDays(1));

        (await CodigosAsync(Comando(Arquivo(0)) with { LeiauteCodigo = "invalido" }, DepoisDaFase)).Should().Equal(
            NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.InscricoesEmAndamento,
            NotasDoEnemErrorCodes.LeiauteIndisponivel, NotasDoEnemErrorCodes.RetornoDeEnvioSuperado);
    }

    [Fact(DisplayName = "Com a configuração mudada, a etapa recusada ou a parte ausente ou inexistente, o envio substituído não aparece")]
    public async Task EnvioSubstituido_DependeDoQueFoiRecusado_NaoAparece()
    {
        SubstituirOEnvio();
        ImportarNotasDoEnemCommand comando = Comando(Arquivo(0));

        (await CodigosAsync(comando with { EtapaProcessoId = _cenario.EtapaSemEnem.Id }, Agora)).Should().Equal(NotasDoEnemErrorCodes.EtapaSemNotaDoEnem);
        (await CodigosAsync(comando with { Parte = new(null, "1") }, Agora)).Should().Equal(NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada);
        (await CodigosAsync(comando with { Parte = new(Guid.NewGuid().ToString(), "1") }, Agora)).Should().Equal(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado);
        (await CodigosAsync(comando with { Parte = new(_envioId.ToString(), "2") }, Agora)).Should().Equal(NotasDoEnemErrorCodes.ParteDoEnvioNaoEncontrada);
        _cenario.PublicarRetificacao(Agora, DivulgacaoDeTeste.FimDoPeriodo);
        (await CodigosAsync(comando, Agora)).Should().Equal(AtoDaBancaErrorCodes.ConfiguracaoMudou);
    }

    [Fact(DisplayName = "Com arquivo que não pode ser lido, o envio substituído não aparece: o arquivo corrigido pode ser um já recebido")]
    public async Task EnvioSubstituido_ArquivoIlegivel_NaoAparece()
    {
        SubstituirOEnvio();
        byte[] grandeDemais = new byte[LimitesDoArquivoDoInep.TamanhoMaximoEmBytes + 1];

        (await CodigosAsync(Comando(Bytes([LinhaDe23Campos(Pessoas[0], 1)])), Agora)).Should().Equal(NotasDoEnemErrorCodes.ArquivoForaDoLeiaute);
        (await CodigosAsync(Comando([]), Agora)).Should().Equal(NotasDoEnemErrorCodes.ArquivoVazio);
        (await CodigosAsync(Comando([]) with { LeiauteCodigo = "invalido" }, Agora)).Should().Equal(
            NotasDoEnemErrorCodes.LeiauteIndisponivel, NotasDoEnemErrorCodes.ArquivoVazio);
        (await CodigosAsync(Comando(grandeDemais) with { LeiauteCodigo = "invalido" }, Agora)).Should().Equal(
            NotasDoEnemErrorCodes.LeiauteIndisponivel, NotasDoEnemErrorCodes.ArquivoGrandeDemais);
    }

    [Theory(DisplayName = "Fora do período, o arquivo já importado só recebe a recusa do envio substituído se esta parte ainda não o recebeu")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EnvioSubstituido_ArquivoJaImportado_DependeDoRecebimentoNaParte(bool jaRecebido)
    {
        SubstituirOEnvio();
        byte[] arquivo = Arquivo(0);
        LoteDeNotasDoEnem lote = LoteComHash(ResumoSha256.DoConteudo(arquivo).Valor, _cenario.ProcessoId, _cenario.EtapaDoEnem.Id);
        _lotes.ObterImportacaoDoMesmoArquivoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, lote.ArquivoHash, Arg.Any<CancellationToken>()).Returns(lote);
        if (jaRecebido)
            _recebimentos.ObterAsync(_envioId, 1, lote.Id, Arg.Any<CancellationToken>()).Returns(RecebimentoDeParteDoEnvio.Registrar(_envioId, 1, lote.Id, new("teste", null, Agora)));

        string[] esperados = jaRecebido ? [NotasDoEnemErrorCodes.ForaDoPeriodoDaFase]
            : [NotasDoEnemErrorCodes.ForaDoPeriodoDaFase, NotasDoEnemErrorCodes.RetornoDeEnvioSuperado];
        (await CodigosAsync(Comando(arquivo), DepoisDaFase)).Should().Equal(esperados);
    }

    [Fact(DisplayName = "Sem outra recusa, só o recebimento confere o envio atual, com o processo já bloqueado")]
    public async Task EnvioSubstituido_SemOutraRecusa_ConferidoUmaVezDepoisDoBloqueio()
    {
        SubstituirOEnvio();
        _geracoes.ClearReceivedCalls();

        (await CodigosAsync(Comando(Arquivo(0)), Agora)).Should().Equal(NotasDoEnemErrorCodes.RetornoDeEnvioSuperado);

        await _geracoes.ReceivedWithAnyArgs(1).ObterIdDoEnvioAtualAsync(default, default, default!, default);
        Received.InOrder(() =>
        {
            _ = _cenario.Processos.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = _geracoes.ObterIdDoEnvioAtualAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, Arg.Any<CancellationToken>());
        });
    }

    private void SubstituirOEnvio() =>
        _geracoes.ObterIdDoEnvioAtualAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());

    private ImportarNotasDoEnemCommand Comando(byte[] conteudo) => new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao,
        _cenario.AtoAutorizado(), "INEP_ENEM_RETORNO", "v1", conteudo, new(_envioId.ToString(), "1"));

    private async Task<IEnumerable<string>> CodigosAsync(ImportarNotasDoEnemCommand comando, DateTimeOffset agora)
    {
        Result<ImportacaoDeNotasDto> resultado = await Importar(comando, agora);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        return resultado.Errors.Select(static recusa => recusa.Error.Code);
    }
}
