namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Predicados;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class AplicabilidadeTodasAsRecusasTests
{
    [Fact]
    public async Task Criar_CondicaoMalformadaEValorForaDoDominio_AcumulaRecusas()
    {
        DadoCandidato opcao = CatalogoDeDadosBuilder.Declarado("OPCAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        opcao.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([opcao]);
        var comando = new CriarModalidadeCommand("EXEMPLO", Nome: "Exemplo", NaturezaLegal: "AMPLA",
            RegraDeAplicabilidade: [[new("OPCAO", "INVALIDO", JsonSerializer.SerializeToElement("A")),
                new("OPCAO", "IGUAL", JsonSerializer.SerializeToElement("FORA"))]]);
        Unifesspa.UniPlus.Kernel.Results.Result<Guid> resultado = await CriarModalidadeCommandHandler.Handle(comando, Substitute.For<IModalidadeRepository>(), dados,
            Substitute.For<IPrecedenciaFaseRepository>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regraDeAplicabilidade[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("regraDeAplicabilidade[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Atualizar_CondicaoMalformadaEValorForaDoDominio_AcumulaRecusas(bool existe)
    {
        IReadOnlyList<FieldError> recusas = await GravarAsync(existe ? 1 : 2, Regra(), Catalogo());
        List<(string?, string)> esperadas = [("regraDeAplicabilidade[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("regraDeAplicabilidade[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio)];
        if (!existe)
        {
            esperadas.Add((null, ModalidadeErrorCodes.NaoEncontrada));
        }

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(esperadas);
    }

    [Fact]
    public async Task Criar_DadoNaoCitavelEValorForaDoDominio_AcumulaRecusas()
    {
        IDadoCandidatoRepository dados = Catalogo();
        DadoCandidato texto = DadosCandidatoDeTeste.Declarado(TipoDoDado.Texto);
        DadoCandidato opcao = (await dados.ListarTodosAsync(CancellationToken.None))[0];
        dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([texto, opcao]);
        var comando = new CriarModalidadeCommand("EXEMPLO", "Exemplo", NaturezaLegal: "AMPLA",
            RegraDeAplicabilidade: [[new(DadosCandidatoDeTeste.Codigo, "IGUAL", JsonSerializer.SerializeToElement("A")),
                new("OPCAO", "IGUAL", JsonSerializer.SerializeToElement("FORA"))]]);
        Result<Guid> resultado = await CriarModalidadeCommandHandler.Handle(comando, Substitute.For<IModalidadeRepository>(), dados,
            Substitute.For<IPrecedenciaFaseRepository>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regraDeAplicabilidade", ModalidadeErrorCodes.AmplaConcorrenciaComCondicao),
            ("regraDeAplicabilidade[0][0].dado", ModalidadeErrorCodes.RegraCitaDadoNaoCitavel),
            ("regraDeAplicabilidade[0][1].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public async Task Criar_ApenasCondicaoMalformada_PreservaRecusa()
    {
        var comando = new CriarModalidadeCommand("EXEMPLO", "Exemplo", NaturezaLegal: "AMPLA",
            RegraDeAplicabilidade: [[new("OPCAO", "INVALIDO", JsonSerializer.SerializeToElement("A"))]]);
        Result<Guid> resultado = await CriarModalidadeCommandHandler.Handle(comando, Substitute.For<IModalidadeRepository>(), Catalogo(),
            Substitute.For<IPrecedenciaFaseRepository>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regraDeAplicabilidade[0][0].operador", "CondicaoDnf.OperadorInvalido"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Gravar_CondicaoMalformadaEDadoNaoCitavel_AcumulaRecusas(int operacao)
    {
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([DadosCandidatoDeTeste.Declarado(TipoDoDado.Texto)]);
        IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>> regra = [[
            new("OPCAO", "INVALIDO", JsonSerializer.SerializeToElement("A")),
            new(DadosCandidatoDeTeste.Codigo, "IGUAL", JsonSerializer.SerializeToElement("A"))]];
        IReadOnlyList<FieldError> recusas = await GravarAsync(operacao, regra, dados);
        List<(string?, string)> esperadas = [("regraDeAplicabilidade[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("regraDeAplicabilidade[0][1].dado", ModalidadeErrorCodes.RegraCitaDadoNaoCitavel)];
        if (operacao == 2)
        {
            esperadas.Add((null, ModalidadeErrorCodes.NaoEncontrada));
        }
        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(esperadas);
    }

    private static async Task<IReadOnlyList<FieldError>> GravarAsync(int operacao,
        IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>> regra, IDadoCandidatoRepository dados)
    {
        IModalidadeRepository repositorio = Substitute.For<IModalidadeRepository>();
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        IPrecedenciaFaseRepository precedencias = Substitute.For<IPrecedenciaFaseRepository>();
        if (operacao == 0)
        {
            Result<Guid> criada = await CriarModalidadeCommandHandler.Handle(new("EXEMPLO", "Exemplo", NaturezaLegal: "AMPLA",
                RegraDeAplicabilidade: regra), repositorio, dados, precedencias, unidade, CancellationToken.None);
            await unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
            return criada.Errors;
        }
        return await AtualizarComRecusasAsync(operacao, regra, dados, repositorio, unidade, precedencias);
    }

    private static async Task<IReadOnlyList<FieldError>> AtualizarComRecusasAsync(int operacao,
        IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>> regra, IDadoCandidatoRepository dados,
        IModalidadeRepository repositorio, IUnitOfWork unidade, IPrecedenciaFaseRepository precedencias)
    {
        Modalidade? modalidade = operacao == 1 ? Modalidade.Criar("EXEMPLO", new DeclaracaoDaModalidade(
            "Exemplo", null, "AMPLA", null, null, null, null, null, null, PredicadoDnf.SemClausula, null, null)).Value : null;
        Guid id = modalidade?.Id ?? Guid.NewGuid();
        repositorio.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns(modalidade);
        Result atualizada = await AtualizarModalidadeCommandHandler.Handle(new(id, "Exemplo", NaturezaLegal: "AMPLA",
            RegraDeAplicabilidade: regra), repositorio, dados, precedencias, unidade, CancellationToken.None);
        await unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        return atualizada.Errors;
    }

    private static IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>> Regra() =>
        [[new("OPCAO", "INVALIDO", JsonSerializer.SerializeToElement("A")),
          new("OPCAO", "IGUAL", JsonSerializer.SerializeToElement("FORA"))]];

    private static IDadoCandidatoRepository Catalogo()
    {
        DadoCandidato opcao = CatalogoDeDadosBuilder.Declarado("OPCAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        opcao.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([opcao]);
        return dados;
    }
}
