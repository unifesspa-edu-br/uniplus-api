namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

using Condicao = Unifesspa.UniPlus.Configuracao.Application.Commands.CondicoesAtendimento.UniqueConstraintViolation;
using Deficiencia = Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDeficiencia.UniqueConstraintViolation;
using Recurso = Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade.UniqueConstraintViolation;

public sealed class CorridaNosCadastrosTests
{
    [Theory]
    [InlineData(0, RestricoesDoBanco.CondicaoDeAtendimentoCodigoAtivos, "codigo", CondicaoAtendimentoErrorCodes.CodigoJaExiste)]
    [InlineData(1, RestricoesDoBanco.RecursoDeAcessibilidadeCodigoAtivos, "codigo", RecursoAcessibilidadeErrorCodes.CodigoJaExiste)]
    [InlineData(1, RestricoesDoBanco.RecursoDeAcessibilidadeNomeAtivos, "nome", RecursoAcessibilidadeErrorCodes.NomeJaExiste)]
    [InlineData(2, RestricoesDoBanco.TipoDeDeficienciaCodigoAtivos, "codigo", TipoDeficienciaErrorCodes.CodigoJaExiste)]
    [InlineData(2, RestricoesDoBanco.TipoDeDeficienciaNomeAtivos, "nome", TipoDeficienciaErrorCodes.NomeJaExiste)]
    public async Task Salvar_RestricaoDeUnicidade_RecusaNoCampo(int cadastro, string restricao, string campo, string codigo)
    {
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        var erro = new PostgresException("violação sintética", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: restricao);
        unitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateException("erro", erro));
        Func<Exception, FieldError?> traduzir = cadastro switch
        {
            0 => Condicao.ConflitoDeUnicidade,
            1 => Recurso.ConflitoDeUnicidade,
            _ => Deficiencia.ConflitoDeUnicidade,
        };

        Result resultado = await GravacaoDoCadastro.SalvarTraduzindoCorridaNoCampoAsync(unitOfWork, traduzir, CancellationToken.None);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal((campo, codigo));
        unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }
}
