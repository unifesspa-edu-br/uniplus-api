namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A leitura dos assinantes da análise da retificação: o registro de quem consultou vem antes do cadastro, a recusa
/// e a falha do registro impedem as leituras, e sem código a consultar nada é registrado nem lido. Os nomes vêm do
/// cadastro atual; quem não está lá aparece só pela posição, e o ToString não cita nome de pessoa.
/// </summary>
public sealed class AssinantesDasFasesNaAnaliseTests
{
    private static readonly DateTimeOffset Agora = new(2027, 3, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly IAssinanteReader _cadastro = Substitute.For<IAssinanteReader>();
    private readonly IUnidadeReader _unidades = Substitute.For<IUnidadeReader>();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly AssinantesDasFasesNaAnalise _leitura;
    private readonly ProcessoSeletivo _processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);

    public AssinantesDasFasesNaAnaliseTests() =>
        _leitura = new(new LeituraDosAssinantesDaConfiguracao(_cadastro, _unidades), _unidades, new RegistroDaLeituraDosAssinantes(_verificador));

    [Fact(DisplayName = "Com assinantes a consultar, o registro de quem consultou vem antes da leitura do cadastro")]
    public async Task ComAssinantes_RegistraAntesDeLerOCadastro()
    {
        Guid unidade = Guid.CreateVersion7();
        ComPermissaoPermitida();
        ComPessoas([new("conta_a", "Ana Fujita", unidade, true, true)]);
        ComUnidade(unidade, "Centro de Ensino", "CEPS");
        RetificacaoPeloDocumento origem = Origem(AssinantesAlterados("fase"), [FaseDeclarada("fase", ["conta_b"])], FaseDaBase(1, "fase", ["conta_a"]));
        (await _leitura.LerAsync(origem, _processo, CancellationToken.None)).IsSuccess.Should().BeTrue();
        ExigirRegistroAntesDaLeitura();
    }

    [Fact(DisplayName = "Cada assinante sai com a posição na lista, o nome do cadastro e a unidade")]
    public async Task ComAssinantesNoCadastro_MostraNomeEUnidade()
    {
        Guid unidade = Guid.CreateVersion7();
        ComPermissaoPermitida();
        ComPessoas(new("conta_a", "Ana Fujita", unidade, true, true), new("conta_b", "Beto Lima", unidade, true, true));
        ComUnidade(unidade, "Centro de Ensino", "CEPS");
        RetificacaoPeloDocumento origem = Origem(AssinantesAlterados("fase"), [FaseDeclarada("fase", ["conta_b"])], FaseDaBase(1, "fase", ["conta_a"]));
        Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>> resultado = await _leitura.LerAsync(origem, _processo, CancellationToken.None);
        AssinantesDaFaseNaRetificacaoDto unica = resultado.Value!.Single();
        unica.FaseChave.Should().Be("fase");
        unica.Antes.Should().Equal(new AssinanteNaRetificacaoDto(1, "Ana Fujita", new UnidadeDoAssinanteDto("Centro de Ensino", "CEPS")));
        unica.Agora.Should().Equal(new AssinanteNaRetificacaoDto(1, "Beto Lima", new UnidadeDoAssinanteDto("Centro de Ensino", "CEPS")));
    }

    [Fact(DisplayName = "Com a permissão negada, a análise devolve a recusa e nem o cadastro nem as unidades são lidos")]
    public async Task ComPermissaoNegada_NaoLeOCadastroNemAsUnidades()
    {
        _verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, PermissaoSelecao.ProcessosConfigurar.Requisito));
        RetificacaoPeloDocumento origem = Origem(AssinantesAlterados("fase"), [FaseDeclarada("fase", ["conta_b"])], FaseDaBase(1, "fase", ["conta_a"]));
        Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>> resultado = await _leitura.LerAsync(origem, _processo, CancellationToken.None);
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        await _cadastro.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default!);
        await _unidades.DidNotReceiveWithAnyArgs().ObterPorIdSemCacheAsync(default!, default!);
    }

    [Fact(DisplayName = "Quando o registro não é gravado, a exceção sobe e nem o cadastro nem as unidades são lidos")]
    public async Task ComFalhaNoRegistro_AExcecaoSePropagaESemLeituras()
    {
        ComPermissaoPermitida();
        _verificador.RegistrarParaCadaAsync(default!, default!, default!, default!, default!).ReturnsForAnyArgs(
            Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("registro fora do ar"))));
        RetificacaoPeloDocumento origem = Origem(AssinantesAlterados("fase"), [FaseDeclarada("fase", ["conta_b"])], FaseDaBase(1, "fase", ["conta_a"]));
        Func<Task> ler = () => _leitura.LerAsync(origem, _processo, CancellationToken.None);
        await ler.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await _cadastro.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default!);
        await _unidades.DidNotReceiveWithAnyArgs().ObterPorIdSemCacheAsync(default!, default!);
    }

    [Fact(DisplayName = "Sem assinantes alterados, nada é registrado nem lido e a análise devolve lista vazia")]
    public async Task SemAssinantesAlterados_NaoRegistraNemLe()
    {
        RetificacaoPeloDocumento origem = Origem(new AlteracoesDoDocumento([]), [FaseDeclarada("fase", ["conta_a"])], FaseDaBase(1, "fase", ["conta_a"]));
        Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>> resultado = await _leitura.LerAsync(origem, _processo, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeEmpty();
        await _verificador.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default!, default!);
        await _cadastro.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default!);
        await _unidades.DidNotReceiveWithAnyArgs().ObterPorIdSemCacheAsync(default!, default!);
    }

    [Fact(DisplayName = "Quando a versão base não foi reidratada, a análise devolve lista vazia sem registrar nem ler")]
    public async Task BaseNaoReidratada_DevolveVazioSemRegistrarNemLer()
    {
        RetificacaoPeloDocumento origem = new(
            new BaseDaRetificacao(null!, PrecondicaoIfMatch.Curinga, "Correção",
                Result<EnvelopeReidratado>.Failure(new DomainError("Codec.Falhou", "O codec não leu a versão."))),
            new DocumentoDaRetificacao(new AlteracoesDoDocumento([]), new PeriodosRetificados([], []), new(new(null, null, null, null, null, null, null), []), new JsonObject()));
        Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>> resultado = await _leitura.LerAsync(origem, _processo, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeEmpty();
        await _verificador.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default!, default!);
        await _cadastro.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default!);
    }

    [Fact(DisplayName = "Quando o cadastro não traz a pessoa, o assinante aparece só com a posição, sem nome nem unidade")]
    public async Task PessoaSemCadastro_SoPosicao()
    {
        ComPermissaoPermitida();
        ComPessoas();
        RetificacaoPeloDocumento origem = Origem(AssinantesAlterados("fase"), [FaseDeclarada("fase", ["conta_b"])], FaseDaBase(1, "fase", ["conta_a"]));
        Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>> resultado = await _leitura.LerAsync(origem, _processo, CancellationToken.None);
        AssinantesDaFaseNaRetificacaoDto unica = resultado.Value!.Single();
        unica.Antes.Should().Equal(new AssinanteNaRetificacaoDto(1, null, null));
        unica.Agora.Should().Equal(new AssinanteNaRetificacaoDto(1, null, null));
    }

    [Fact(DisplayName = "Quando a unidade não é encontrada, o assinante mostra o nome e unidade nula")]
    public async Task UnidadeAusente_NomeSemUnidade()
    {
        ComPermissaoPermitida();
        ComPessoas([new("conta_a", "Ana Fujita", Guid.CreateVersion7(), true, true)]);
        RetificacaoPeloDocumento origem = Origem(AssinantesAlterados("fase"), [], FaseDaBase(1, "fase", ["conta_a"]));
        Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>> resultado = await _leitura.LerAsync(origem, _processo, CancellationToken.None);
        resultado.Value!.Single().Antes.Should().Equal(new AssinanteNaRetificacaoDto(1, "Ana Fujita", null));
    }

    [Fact(DisplayName = "Pessoa inativa no cadastro aparece com o nome, porque a lista guarda quem já assinou")]
    public async Task PessoaInativa_MostraONome()
    {
        ComPermissaoPermitida();
        ComPessoas([new("conta_a", "Ana Fujita", Guid.CreateVersion7(), false, true)]);
        RetificacaoPeloDocumento origem = Origem(AssinantesAlterados("fase"), [FaseDeclarada("fase", ["conta_a"])], FaseDaBase(1, "fase", ["conta_a"]));
        Result<IReadOnlyList<AssinantesDaFaseNaRetificacaoDto>> resultado = await _leitura.LerAsync(origem, _processo, CancellationToken.None);
        resultado.Value!.Single().Antes.Should().Equal(new AssinanteNaRetificacaoDto(1, "Ana Fujita", null));
    }

    [Fact(DisplayName = "Com assinantes em várias fases, o cadastro é lido uma única vez, com todos os códigos")]
    public async Task VariasFases_LeOCadastroUmaVez()
    {
        ComPermissaoPermitida();
        ComPessoas(new("conta_a", "Ana Fujita", Guid.CreateVersion7(), true, true), new("conta_b", "Beto Lima", Guid.CreateVersion7(), true, true));
        RetificacaoPeloDocumento origem = Origem(AssinantesAlterados("fase", "outra"),
            [FaseDeclarada("fase", ["conta_a"]), FaseDeclarada("outra", ["conta_b"], posicao: 1)], FaseDaBase(1, "fase", ["conta_a"]), FaseDaBase(2, "outra", ["conta_b"]));
        (await _leitura.LerAsync(origem, _processo, CancellationToken.None)).IsSuccess.Should().BeTrue();
        await _cadastro.Received(1).ListarPorCodigosAsync(
            Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Count == 2 && codigos.Contains("conta_a") && codigos.Contains("conta_b")),
            Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O ToString dos DTOs da análise não cita nomes de pessoas")]
    public void ToStringDosDtos_NaoCitaNomes()
    {
        AssinantesDaFaseNaRetificacaoDto fase = new("fase", "Resultado", [new(1, "Ana Fujita", new UnidadeDoAssinanteDto("Centro de Ensino", "CEPS"))], []);
        fase.ToString().Should().Be("AssinantesDaFaseNaRetificacaoDto");
        fase.Antes.Single().ToString().Should().Be("AssinanteNaRetificacaoDto");
        fase.ToString().Should().NotContain("Ana");
    }

    private RetificacaoPeloDocumento Origem(AlteracoesDoDocumento alteracoes, FaseNoDocumento[] declaradas, params FaseCronograma[] fasesDaBase)
    {
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDeTeste.ComCronograma(
            ConfiguracaoPublicadaDeTeste.DoProcesso(_processo), new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, fasesDaBase));
        EnvelopeReidratado envelope = new(configuracao,
            DadosEdital.Criar("001/2026", Agora, Agora.AddDays(30), Guid.CreateVersion7()).Value!,
            ProcessoSeletivoConformeBuilder.HashFixo, "America/Sao_Paulo", null, null, new DadosDeCatalogoDaConfiguracaoPublicada());
        DeclaracoesDoDocumento declaracoes = new(new(null, null, null, null, null, null, null), declaradas);
        DocumentoDaRetificacao documento = new(alteracoes, new PeriodosRetificados([], []), declaracoes, new JsonObject());
        return new(new BaseDaRetificacao(null!, PrecondicaoIfMatch.Curinga, "Correção", Result<EnvelopeReidratado>.Success(envelope)), documento);
    }

    private static FaseCronograma FaseDaBase(int ordem, string chave, IReadOnlyList<string>? assinantes) =>
        FaseCronograma.Criar(ChaveLocal.Criar(chave).Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(ordem, Inicio: Agora, Fim: Agora.AddDays(5), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar)], RegraRecurso: null),
            [], assinantes).Value!;

    private static FaseNoDocumento FaseDeclarada(string chave, IReadOnlyList<string>? assinantes, int posicao = 0) =>
        new FaseNoDocumento(posicao, chave, new("RESULTADO", "CEPS"), new(null, null), new([], null, null), [], null) with { Assinantes = assinantes };

    private static AlteracoesDoDocumento AssinantesAlterados(params string[] chaves) =>
        new([.. chaves.Select(chave => new AlteracoesDoDocumento.Alteracao("/cronograma/fases", chave, "assinantes", "/cronograma/fases/0/assinantes", TipoDaAlteracao.CampoAlterado))]);

    private void ComPermissaoPermitida() =>
        _verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Permitido, PermissaoSelecao.ProcessosConfigurar.Requisito));

    private void ComPessoas(params AssinanteView[] pessoas) =>
        _cadastro.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(pessoas);

    private void ComUnidade(Guid unidadeId, string nome, string sigla) =>
        _unidades.ObterPorIdSemCacheAsync(unidadeId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeView(unidadeId, sigla, sigla.ToLowerInvariant(), sigla.ToLowerInvariant(), nome, null, "ADMINISTRATIVA", false, null));

    private void ExigirRegistroAntesDaLeitura() =>
        Received.InOrder(() =>
        {
            _ = _verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
            _ = _cadastro.Received(1).ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
        });
}
