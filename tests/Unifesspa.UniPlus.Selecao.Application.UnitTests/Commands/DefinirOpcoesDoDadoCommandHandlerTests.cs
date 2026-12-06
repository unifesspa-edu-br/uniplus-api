namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class DefinirOpcoesDoDadoCommandHandlerTests
{
    [Fact(DisplayName = "Opções válidas de dado com opções do processo substituem as anteriores e são gravadas")]
    public async Task Handle_OpcoesValidas_SubstituiEGrava()
    {
        ProcessoSeletivo processo = CriarProcesso();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        DefinirOpcoesDoDadoCommand comando = new(
            processo.Id, "CATEGORIA_RENDA_MEMBRO_FAMILIA", [new("RURAL", "Rural"), new("URBANA", "Urbana")]);

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            comando, CriarRepositorio(processo), CriarReader(), unitOfWork, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        processo.OpcoesDeclaradas.Select(static o => o.Codigo).Should().Equal("RURAL", "URBANA");
        await unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ListaVaziaComQuantidades_RecusaMaximaSemGravar()
    {
        ProcessoSeletivo processo = CriarProcesso();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        IDadoCandidatoReader reader = CriarReader();
        DadoCandidatoView dado = (await reader.ObterPorCodigoAsync("CATEGORIA_RENDA_MEMBRO_FAMILIA", CancellationToken.None))!;
        reader.ObterPorCodigoAsync(dado.Codigo, Arg.Any<CancellationToken>())
            .Returns(dado with { Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores) });

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            new DefinirOpcoesDoDadoCommand(processo.Id, dado.Codigo, [], 0, 1), CriarRepositorio(processo), reader, unitOfWork, CancellationToken.None);

        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(OpcoesDoDadoErrorCodes.QuantidadeMaximaMaiorQueOpcoes);
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Lista de opções ausente é recusada no campo opcoes, sem ler o catálogo nem gravar")]
    public async Task Handle_ListaAusente_RecusaSemGravar()
    {
        ProcessoSeletivo processo = CriarProcesso();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            new DefinirOpcoesDoDadoCommand(processo.Id, "CATEGORIA_RENDA_MEMBRO_FAMILIA", null),
            CriarRepositorio(processo), reader, unitOfWork, CancellationToken.None);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("opcoes", CodigosDeValidacao.Obrigatorio));
        reader.ReceivedCalls().Should().BeEmpty();
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Dado fora do catálogo é recusado pela origem das opções, sem gravar")]
    public async Task Handle_DadoForaDoCatalogo_RecusaSemGravar()
    {
        ProcessoSeletivo processo = CriarProcesso();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            new DefinirOpcoesDoDadoCommand(processo.Id, "DADO_INEXISTENTE", [new OpcaoDoDadoInput("RURAL", "Rural")]),
            CriarRepositorio(processo), Substitute.For<IDadoCandidatoReader>(), unitOfWork, CancellationToken.None);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("dadoCodigo", OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel));
        processo.OpcoesDeclaradas.Should().BeEmpty();
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(" CATEGORIA_RENDA_MEMBRO_FAMILIA")]
    [InlineData("CATEGORIA_RENDA_MEMBRO_FAMILIA ")]
    [InlineData("categoria_renda")]
    public async Task Handle_CodigoDeDadoDiferenteDoCatalogo_Recusa(string codigo)
    {
        ProcessoSeletivo processo = CriarProcesso();
        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            new DefinirOpcoesDoDadoCommand(processo.Id, codigo, [new OpcaoDoDadoInput("RURAL", "Rural")]),
            CriarRepositorio(processo), CriarReader(), Substitute.For<IUnitOfWork>(), CancellationToken.None);

        resultado.Error!.Code.Should().Be("OpcoesDoDado.OrigemDasOpcoesIncompativel");
        resultado.Error.Message.Should().NotContain(codigo);
        processo.OpcoesDeclaradas.Should().BeEmpty();
    }

    [Theory(DisplayName = "Declarar opções para dado cuja fonte não é o processo, fora do catálogo ou agregado de grupo é recusado")]
    [InlineData(FonteValoresDado.Catalogo, "CAMPO_FORMULARIO:COR_RACA")]
    [InlineData(null, "CAMPO_FORMULARIO:COR_RACA")]
    [InlineData(FonteValoresDado.OpcoesDoProcesso, "RESUMO_DE_GRUPO:COR_RACA_MEMBRO")]
    public async Task Handle_FonteQueNaoEhDoProcesso_Recusa(FonteValoresDado? fonte, string binding)
    {
        ProcessoSeletivo processo = CriarProcesso();
        IProcessoSeletivoRepository repositorio = CriarRepositorio(processo);
        IDadoCandidatoReader reader = ReaderDaFonte(fonte, binding);

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            new DefinirOpcoesDoDadoCommand(processo.Id, "COR_RACA", [new OpcaoDoDadoInput("PRETA", "Preta")]),
            repositorio, reader, Substitute.For<IUnitOfWork>(), CancellationToken.None);

        resultado.Error!.Code.Should().Be("OpcoesDoDado.OrigemDasOpcoesIncompativel");
        processo.OpcoesDeclaradas.Should().BeEmpty();
    }

    private static IDadoCandidatoReader ReaderDaFonte(FonteValoresDado? fonte, string binding)
    {
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();
        reader.ObterPorCodigoAsync("COR_RACA", Arg.Any<CancellationToken>()).Returns(fonte is null
            ? null
            : new DadoCandidatoView(Guid.CreateVersion7(), "COR_RACA", "Cor ou raça", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado),
                CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), ["PRETA"], "INSCRICAO", binding, null, (fonte is { } fonteInformada ? CodigoComRotulo<FonteValoresDado>.De(fonteInformada) : null), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
            { Dependencias = [] });
        return reader;
    }

    [Fact(DisplayName = "Retirar do dado de membro uma opção que a condição de um agregado cita é recusado")]
    public async Task Handle_OpcaoCitadaPeloAgregado_Recusa()
    {
        ProcessoSeletivo processo = CriarProcesso();
        PrepararRegras(processo);
        IProcessoSeletivoRepository repositorio = CriarRepositorio(processo);
        IDadoCandidatoReader reader = CriarReader();

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            new DefinirOpcoesDoDadoCommand(processo.Id, "CATEGORIA_RENDA_MEMBRO_FAMILIA", [new OpcaoDoDadoInput("URBANA", "Urbana")]),
            repositorio, reader, Substitute.For<IUnitOfWork>(), CancellationToken.None);

        resultado.Error!.Code.Should().Be(OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada);
    }
    [Fact]
    public async Task Handle_OpcaoSemRotulo_ApontaOCampoDaOpcao()
    {
        ProcessoSeletivo processo = CriarProcesso();
        IProcessoSeletivoRepository repositorio = CriarRepositorio(processo);
        DefinirOpcoesDoDadoCommand comando = new(processo.Id, "CATEGORIA_RENDA_MEMBRO_FAMILIA", [new("RURAL", "")]);

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            comando, repositorio, CriarReader(), Substitute.For<IUnitOfWork>(), CancellationToken.None);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("opcoes[0].rotulo");
    }

    [Fact(DisplayName = "Dado fora do catálogo, código repetido e limites em dado de valor único são recusados juntos")]
    public async Task Handle_VariasRecusasDoAgregado_SaemJuntas()
    {
        ProcessoSeletivo processo = CriarProcesso();
        DefinirOpcoesDoDadoCommand comando = new(processo.Id, "DADO_INEXISTENTE", [new("RURAL", "Rural"), new("RURAL", "Outra")], null, 1);

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            comando, CriarRepositorio(processo), Substitute.For<IDadoCandidatoReader>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);

        resultado.Errors.Select(static e => e.Error.Code).Should().Contain([
            OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel, OpcoesDoDadoErrorCodes.CodigoRepetido]);
        processo.OpcoesDeclaradas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Dado gerido pelo atendimento especializado é recusado pelo agregado")]
    public async Task Handle_DadoDoAtendimento_Recusa()
    {
        ProcessoSeletivo processo = CriarProcesso();
        DefinirOpcoesDoDadoCommand comando = new(processo.Id, "CONDICAO_ATENDIMENTO", [new("PCD", "Pessoa com deficiência")]);

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            comando, CriarRepositorio(processo), CriarReader(), Substitute.For<IUnitOfWork>(), CancellationToken.None);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(
            ("dadoCodigo", OpcoesDoDadoErrorCodes.GeridasPeloAtendimentoEspecializado));
    }

    [Fact(DisplayName = "Conflito de concorrência ao gravar descarta as alterações e devolve a falha de concorrência")]
    public async Task Handle_ConflitoDeConcorrencia_DescartaEDevolveFalha()
    {
        ProcessoSeletivo processo = CriarProcesso();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateConcurrencyException("conflito sintético de teste"));
        DefinirOpcoesDoDadoCommand comando = new(processo.Id, "CATEGORIA_RENDA_MEMBRO_FAMILIA", [new("RURAL", "Rural")]);

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            comando, CriarRepositorio(processo), CriarReader(), unitOfWork, CancellationToken.None);

        resultado.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.ConflitoDeConcorrencia);
        unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Processo inexistente é recusado antes da conferência das opções, sem ler o catálogo de dados do candidato")]
    public async Task Handle_ProcessoInexistenteComOpcaoSemRotulo_RecusaPeloProcesso()
    {
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();

        Result resultado = await HandleOpcaoSemRotuloAsync(Substitute.For<IProcessoSeletivoRepository>(), reader, Guid.CreateVersion7());

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        reader.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Processo publicado é recusado antes da conferência das opções, sem ler o catálogo de dados do candidato")]
    public async Task Handle_ProcessoPublicadoComOpcaoSemRotulo_RecusaPelaSituacao()
    {
        ProcessoSeletivo processo = ApoioDaCascataDeRemanejamento.NovoProcessoPublicado();
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();

        Result resultado = await HandleOpcaoSemRotuloAsync(CriarRepositorio(processo), reader, processo.Id);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.MutacaoPosPublicacaoBloqueada");
        reader.ReceivedCalls().Should().BeEmpty();
    }

    private static async Task<IDadoCandidatoReader> ReaderDoEnemAsync()
    {
        IDadoCandidatoReader reader = CriarReader();
        DadoCandidatoView dado = (await reader.ObterPorCodigoAsync("CATEGORIA_RENDA_MEMBRO_FAMILIA", CancellationToken.None))!;
        reader.ObterPorCodigoAsync(EdicaoDoEnem.Dado, Arg.Any<CancellationToken>()).Returns(dado with
        {
            Codigo = EdicaoDoEnem.Dado,
            Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores),
        });
        return reader;
    }

    private static ConfiguracaoClassificacao ClassificacaoEnemLocal() => ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
    {
        RegraCalculo = ReferenciaRegra.De(RegraDeCalculoDaNota.MediaPonderada.Codigo(), "v1", new string('a', 64)),
        RegraArredondamento = ReferenciaRegra.De(RegraDeArredondamentoDaNota.Truncar.Codigo(), "v1", new string('b', 64)),
        CasasArredondamento = 2,
        RegraOrdemAlocacao = ReferenciaRegra.De(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "v1", new string('b', 64)),
        BaseadoEmEnem = true,
        ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
        QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
        EscalaNotaFinal = 100m,
    }).Value!;

    private static async Task<Result> ExecutarAsync(IReadOnlyList<OpcaoDoDadoInput> opcoes, int? minima = null, int? maxima = null)
    {
        ProcessoSeletivo processo = CriarProcesso();
        IDadoCandidatoReader reader = CriarReader();
        const string Dado = "CATEGORIA_RENDA_MEMBRO_FAMILIA";
        DadoCandidatoView dado = (await reader.ObterPorCodigoAsync(Dado, CancellationToken.None))!;
        reader.ObterPorCodigoAsync(Dado, Arg.Any<CancellationToken>())
            .Returns(dado with { Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores) });
        return await DefinirOpcoesDoDadoCommandHandler.Handle(new(processo.Id, Dado, opcoes, minima, maxima),
            CriarRepositorio(processo), reader, Substitute.For<IUnitOfWork>(), CancellationToken.None);
    }

    private static Task<Result> HandleOpcaoSemRotuloAsync(IProcessoSeletivoRepository repositorio, IDadoCandidatoReader reader, Guid processoId) =>
        DefinirOpcoesDoDadoCommandHandler.Handle(
            new DefinirOpcoesDoDadoCommand(processoId, "CATEGORIA_RENDA_MEMBRO_FAMILIA", [new("RURAL", "")]),
            repositorio, reader, Substitute.For<IUnitOfWork>(), CancellationToken.None);

    private static ProcessoSeletivo CriarProcesso() => ProcessoSeletivo.Criar(
        "PS Opções", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static void PrepararRegras(ProcessoSeletivo processo)
    {
        processo.DefinirOpcoesSemLimites(
            "CATEGORIA_RENDA_MEMBRO_FAMILIA", [OpcaoDoDado.Criar("CATEGORIA_RENDA_MEMBRO_FAMILIA", "RURAL", "Rural", 0).Value!])
            .IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao(
        [
            ConfiguracaoDerivacaoDado.Criar("RENDA_RURAL",
            [
                RegraDerivacaoConfigurada.Criar(0, "SIM",
                    [CondicaoRegraDerivacao.Criar(0, "CATEGORIAS_RENDA_FAMILIA", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "RURAL" })).Value!]).Value!,
            ]).Value!,
        ]).IsSuccess.Should().BeTrue();
    }

    private static IDadoCandidatoReader CriarReader()
    {
        DadoCandidatoView membro = new(Guid.CreateVersion7(), "CATEGORIA_RENDA_MEMBRO_FAMILIA", "Categoria de renda", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado),
            CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null, "HABILITACAO", "CAMPO_FORMULARIO:CATEGORIA_RENDA_MEMBRO_FAMILIA", null, CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, Escopo: CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")), ProtecaoAprovada: true)
        { Dependencias = [] };
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();
        reader.ObterPorCodigoAsync("CATEGORIA_RENDA_MEMBRO_FAMILIA", Arg.Any<CancellationToken>()).Returns(membro);
        reader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
        [
            membro,
            new DadoCandidatoView(Guid.CreateVersion7(), "CATEGORIAS_RENDA_FAMILIA", "Categorias de renda da família", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao),
                CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), null, "HABILITACAO", "RESUMO_DE_GRUPO:CATEGORIA_RENDA_MEMBRO_FAMILIA", null, CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        ]));

        return reader;
    }
    private static IProcessoSeletivoRepository CriarRepositorio(ProcessoSeletivo processo)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return repositorio;
    }
}
