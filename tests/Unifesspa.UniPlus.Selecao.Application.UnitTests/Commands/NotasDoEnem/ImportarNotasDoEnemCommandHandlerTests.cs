namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using System.Security.Cryptography;
using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

/// <summary>
/// A importação do retorno do INEP: o arquivo é conferido antes de qualquer trava ou gravação, o
/// índice cego é calculado fora da trava do processo, e reimportar o arquivo do lote vigente não cria
/// outro lote.
/// </summary>
public sealed class ImportarNotasDoEnemCommandHandlerTests
{
    private const string Edicao = "2025";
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

    public ImportarNotasDoEnemCommandHandlerTests()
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
            new ImportarNotasDoEnemCommand(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, _cenario.AtoAutorizado(), leiaute, "v1", conteudo, new(_envioId.ToString(), "1")),
            agora ?? CenarioDoEnemDeTeste.DepoisDoEncerramento);

    private Task<Result<ImportacaoDeNotasDto>> Importar(ImportarNotasDoEnemCommand command, DateTimeOffset agora)
    {
        ResolvedorDoEscopoDeNotasDoEnem escopos = _cenario.Escopos(agora);
        RelogioFixo relogio = new(agora);
        ResolvedorFusoDeTeste fuso = new();
        ConferenciaDoArquivoDepoisDaPublicacao depoisDaPublicacao = new(_lotes, _cenario.Preliminar());
        PreparacaoDaImportacaoDeNotas preparacao = new(escopos, _indices, fuso, relogio, new(_geracoes), _inscritos, depoisDaPublicacao);
        ImportacaoDasNotasDoEnem importacao = new(_lotes, _inscritos, _usuario);
        RegistroDoRecebimentoDoRetorno registro = new(_recebimentos, _usuario, NullLogger<RecebimentoDoRetornoDoInep>.Instance, relogio);
        RecebimentoDoRetornoDoInep recebimento = new(importacao, _lotes, _recebimentos, _geracoes, escopos,
            new ConferenciaDoRecebimentoDoRetorno(fuso, depoisDaPublicacao), registro);
        return ImportarNotasDoEnemCommandHandler.Handle(command, preparacao, recebimento, _cenario.Processos, _unitOfWork, registro, CancellationToken.None);
    }

    private static byte[] Arquivo(params int[] pessoas) => Bytes([.. pessoas.Select(i => Linha(Pessoas[i], i + 1))]);

    private LoteDeNotasDoEnem LoteComHash(string hash, Guid processo, Guid etapa, Guid? versao = null) =>
        LoteDeNotasDoEnem.Registrar(
            new(processo, etapa, Edicao), new("INEP_ENEM_RETORNO", "v1", new string('a', 64), hash), new("sub", null, CenarioDoEnemDeTeste.DepoisDoEncerramento), 0,
            versao ?? _cenario.VersaoId, new ResultadoDoCruzamento([], [], []), new([], []));

    [Fact(DisplayName = "arquivo fora do leiaute é recusado sem calcular índice, sem travar o processo e sem gravar")]
    public async Task Importar_EstruturaInvalida_NaoToca()
    {
        Result<ImportacaoDeNotasDto> resultado = await Importar(Bytes([LinhaDe23Campos(Pessoas[0], 1)]));

        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.ArquivoForaDoLeiaute);
        resultado.Errors.Should().ContainSingle().Which.Should().Be(new FieldError("arquivo", resultado.Error, Posicao: new(1, null)));
        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
        await _cenario.Processos.DidNotReceiveWithAnyArgs().TravarAsync(default, default);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "código de situação desconhecido recusa o arquivo inteiro com o erro dedicado")]
    public async Task Importar_SituacaoDesconhecida_ErroDedicado()
    {
        byte[] arquivo = Bytes([Linha(Pessoas[0], 1, situacoes: ["7", "7", "7", "7", "9"])]);

        Result<ImportacaoDeNotasDto> resultado = await Importar(arquivo);

        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.CodigoDeSituacaoDesconhecido);
        resultado.Errors.Should().ContainSingle().Which.Should().Be(new FieldError("arquivo", resultado.Error, Posicao: new(1, 13)));
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Fact(DisplayName = "escopo inválido, leiaute de envio e arquivo vazio são recusados antes de ler o arquivo")]
    public async Task Importar_EscopoELeiaute_Recusa()
    {
        (await Importar(Arquivo(0), leiaute: "INEP_ENEM_ENVIO")).Error!.Code.Should().Be(NotasDoEnemErrorCodes.LeiauteIndisponivel);
        (await Importar([])).Error!.Code.Should().Be(NotasDoEnemErrorCodes.ArquivoVazio);

        Result<ImportacaoDeNotasDto> outraEtapa = await Importar(
            new ImportarNotasDoEnemCommand(_cenario.ProcessoId, _cenario.EtapaSemEnem.Id, Edicao, _cenario.AtoAutorizado(), "INEP_ENEM_RETORNO", "v1", Arquivo(0), new(Guid.NewGuid().ToString(), "1")),
            CenarioDoEnemDeTeste.DepoisDoEncerramento);
        outraEtapa.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EtapaSemNotaDoEnem);

        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
        await _cenario.Processos.DidNotReceiveWithAnyArgs().TravarAsync(default, default);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Fact(DisplayName = "com as inscrições abertas, no último instante inclusive, a importação é recusada antes de ler o arquivo e nada é gravado")]
    public async Task Importar_InscricoesAbertas_Recusa()
    {
        foreach (DateTimeOffset agora in new[] { DivulgacaoDeTeste.FimDoPeriodo.AddDays(-5), DivulgacaoDeTeste.FimDoPeriodo })
        {
            Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0), agora: agora);

            resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.InscricoesEmAndamento);
            resultado.Error.Message.Should().Contain("30/01/2026 às 21h00");
        }

        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
        await _cenario.Processos.DidNotReceiveWithAnyArgs().TravarAsync(default, default);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "um instante depois do encerramento das inscrições a importação grava o lote")]
    public async Task Importar_LogoDepoisDoEncerramento_Grava()
    {
        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0), agora: DivulgacaoDeTeste.FimDoPeriodo.AddTicks(1));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "a retificação que prorroga as inscrições adia a importação")]
    public async Task Importar_InscricoesProrrogadas_Recusa()
    {
        DateTimeOffset novoFim = DivulgacaoDeTeste.FimDoPeriodo.AddDays(7);
        _cenario.ProrrogarInscricoesAte(novoFim);

        (await Importar(Arquivo(0), agora: DivulgacaoDeTeste.FimDoPeriodo.AddDays(1))).Error!.Code.Should().Be(NotasDoEnemErrorCodes.InscricoesEmAndamento);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        (await Importar(Arquivo(0), agora: novoFim.AddDays(1))).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "a retificação divulgada depois da primeira conferência e antes da gravação adia a importação")]
    public async Task Importar_ProrrogadaDuranteATrava_Recusa()
    {
        _cenario.Processos.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _cenario.ProrrogarInscricoesAte(DivulgacaoDeTeste.FimDoPeriodo.AddDays(7));
                return Task.CompletedTask;
            });

        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0));

        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.InscricoesEmAndamento);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Fact(DisplayName = "a retificação que passa a vigorar depois da autorização recusa a importação na preparação, antes de ler o arquivo e travar o processo")]
    public async Task Importar_ConfiguracaoMudouAntesDaPreparacao_RecusaSemTravar()
    {
        DateTimeOffset vigora = CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(10);
        _cenario.PublicarRetificacao(vigora, DivulgacaoDeTeste.FimDoPeriodo);

        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0), agora: vigora.AddMinutes(1));

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
        await _cenario.Processos.DidNotReceiveWithAnyArgs().TravarAsync(default, default);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "a retificação que passa a vigorar entre a preparação e o bloqueio recusa a importação com a configuração mudou, sem gravar")]
    public async Task Importar_ConfiguracaoMudouEntreAPreparacaoEATrava_RecusaSemGravar()
    {
        DateTimeOffset agora = CenarioDoEnemDeTeste.DepoisDoEncerramento;
        _cenario.Processos.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _cenario.PublicarRetificacao(agora, DivulgacaoDeTeste.FimDoPeriodo);
                return Task.CompletedTask;
            });

        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0), agora: agora);

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        await _indices.Received(1).CalcularAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "o índice cego é calculado antes de travar o processo")]
    public async Task Importar_IndiceCalculadoAntesDaTrava()
    {
        await Importar(Arquivo(0, 1));

        Received.InOrder(() =>
        {
            _ = _indices.CalcularAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
            _ = _cenario.Processos.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = _lotes.ObterImportacaoDoMesmoArquivoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, Arg.Any<string>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "arquivo novo cria um lote com os totais do cruzamento, do usuário autenticado")]
    public async Task Importar_ArquivoNovo_CriaLote()
    {
        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0, 1, 5));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Criado.Should().BeTrue();
        resultado.Value.TotalDeInscritosAtualizados.Should().Be(2);
        await _lotes.Received(1).AdicionarAsync(Arg.Any<LoteDeNotasDoEnem>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "o arquivo do lote vigente devolve o lote existente, sem criar outro")]
    public async Task Importar_ArquivoDoVigente_DevolveOExistente()
    {
        byte[] arquivo = Arquivo(0, 1);
        LoteDeNotasDoEnem vigente = LoteComHash(Convert.ToHexStringLower(SHA256.HashData(arquivo)), _cenario.ProcessoId, _cenario.EtapaDoEnem.Id);
        _lotes.ObterImportacaoDoMesmoArquivoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, vigente.ArquivoHash, Arg.Any<CancellationToken>()).Returns(vigente);

        Result<ImportacaoDeNotasDto> resultado = await Importar(arquivo);

        resultado.Value!.Criado.Should().BeTrue();
        resultado.Value.Id.Should().Be(vigente.Id);
        resultado.Value.TotalDeInscritosAtualizados.Should().Be(vigente.TotalDeInscritosAtualizados);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Fact(DisplayName = "arquivo ainda não importado cria lote novo")]
    public async Task Importar_ArquivoAindaNaoImportado_CriaNovaImportacao()
    {
        LoteDeNotasDoEnem vigente = LoteComHash(new string('b', 64), _cenario.ProcessoId, _cenario.EtapaDoEnem.Id);
        _lotes.ObterImportacaoDoMesmoArquivoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, vigente.ArquivoHash, Arg.Any<CancellationToken>()).Returns(vigente);

        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0, 1));

        resultado.Value!.Criado.Should().BeTrue();
        resultado.Value.Id.Should().NotBe(vigente.Id);
        await _lotes.Received(1).AdicionarAsync(Arg.Any<LoteDeNotasDoEnem>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "o mesmo arquivo sob outra versão divulgada do edital devolve a importação existente")]
    public async Task Importar_MesmoArquivoSobOutraVersao_DevolveLoteExistente()
    {
        byte[] arquivo = Arquivo(0, 1);
        LoteDeNotasDoEnem vigente = LoteComHash(
            Convert.ToHexStringLower(SHA256.HashData(arquivo)), _cenario.ProcessoId, _cenario.EtapaDoEnem.Id, versao: Guid.CreateVersion7());
        _lotes.ObterImportacaoDoMesmoArquivoAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, Edicao, vigente.ArquivoHash, Arg.Any<CancellationToken>()).Returns(vigente);

        Result<ImportacaoDeNotasDto> resultado = await Importar(arquivo);

        resultado.Value!.Criado.Should().BeTrue();
        resultado.Value.Id.Should().Be(vigente.Id);
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "o lote grava uma avaliação por oferta concorrida de cada inscrição, com a nota exata de quem tem linha")]
    public async Task Importar_ArquivoNovo_GravaUmaAvaliacaoPorOfertaConcorrida()
    {
        LoteDeNotasDoEnem? gravado = null;
        await _lotes.AdicionarAsync(Arg.Do<LoteDeNotasDoEnem>(l => gravado = l), Arg.Any<CancellationToken>());

        await Importar(Arquivo(0));

        gravado.Should().NotBeNull();
        gravado!.Avaliacoes.Should().HaveCount(2);
        gravado.Avaliacoes.Where(a => a.Situacao == SituacaoDaAvaliacao.Apurada).Should().HaveCount(2);
        gravado.Avaliacoes.Should().NotContain(a => a.Situacao == SituacaoDaAvaliacao.InscritoSemLinha);
        gravado.Avaliacoes.Select(a => a.OfertaCursoId).Distinct().Should().BeEquivalentTo([_cenario.OfertaTecnologica, _cenario.OfertaHumanistica]);
    }

    [Fact(DisplayName = "inscrição que concorre a curso fora do edital divulgado recusa o lote inteiro, sem gravar nada")]
    public async Task Importar_OfertaForaDoEdital_RecusaOLote()
    {
        _inscritos.ListarAsync(_cenario.ProcessoId, Edicao, Arg.Any<CancellationToken>())
            .Returns([
                new InscritoDaEdicao(Guid.CreateVersion7(), Indice(Pessoas[0].Cpf), [_cenario.OfertaTecnologica]),
                new InscritoDaEdicao(Guid.CreateVersion7(), Indice(Pessoas[1].Cpf), [_cenario.OfertaTecnologica, Guid.CreateVersion7()]),
            ]);

        Result<ImportacaoDeNotasDto> resultado = await Importar(Arquivo(0, 1));

        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.OfertaDeInscricaoForaDoEdital);
        resultado.Error.Message.Should().StartWith("1 ");
        await _lotes.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
    [Fact]
    public async Task Importar_LinhasEmConflito_GravaAvaliacoesPorLinhaECurso()
    {
        LoteDeNotasDoEnem? gravado = null;
        await _lotes.AdicionarAsync(Arg.Do<LoteDeNotasDoEnem>(lote => gravado = lote), Arg.Any<CancellationToken>());
        byte[] arquivo = Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[0], 2, notas: ["500", "500", "500", "500", "500"])]);

        Result<ImportacaoDeNotasDto> resultado = await Importar(arquivo);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        gravado.Should().NotBeNull();
        ConferirAvaliacoesDasLinhas(gravado!);
        gravado!.Avaliacoes.Should().HaveCount(2).And.OnlyContain(a => a.Situacao == SituacaoDaAvaliacao.EmConflito);
    }

    private void ConferirAvaliacoesDasLinhas(LoteDeNotasDoEnem lote)
    {
        LinhaDoConflitoDoRetorno[] linhas = [.. lote.Ocorrencias.SelectMany(o => o.LinhasDoConflito)];
        linhas.Select(linha => linha.NumeroDaLinha).Should().BeEquivalentTo([1, 2]);
        ConferirAvaliacao(linhas, 1, _cenario.OfertaTecnologica, 6292.05m, 8.5m);
        ConferirAvaliacao(linhas, 1, _cenario.OfertaHumanistica, 7958.65m, 10.5m);
        ConferirAvaliacao(linhas, 2, _cenario.OfertaTecnologica, 4250m, 8.5m);
        ConferirAvaliacao(linhas, 2, _cenario.OfertaHumanistica, 5250m, 10.5m);
    }

    private static void ConferirAvaliacao(LinhaDoConflitoDoRetorno[] linhas, int numero, Guid curso, decimal soma, decimal pesos)
    {
        LinhaDoConflitoDoRetorno linha = linhas.Single(item => item.NumeroDaLinha == numero);
        linha.Avaliacoes.Should().HaveCount(2);
        AvaliacaoDoConflito avaliacao = linha.Avaliacoes.Single(item => item.OfertaCursoId == curso);
        avaliacao.SomaPonderada.Should().Be(soma);
        avaliacao.SomaDosPesos.Should().Be(pesos);
    }
}
