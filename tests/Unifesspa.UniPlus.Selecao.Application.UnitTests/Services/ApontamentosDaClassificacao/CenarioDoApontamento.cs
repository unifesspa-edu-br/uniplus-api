namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ApontamentosDaClassificacao;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O processo, a banca e o cálculo do parecer, com os apontamentos de erro que a banca faz sobre ele.</summary>
internal sealed class CenarioDoApontamento
{
    internal const string Texto = "a nota da segunda área não é a do boletim";

    internal readonly IApontamentosDeErroRepository Apontamentos = Substitute.For<IApontamentosDeErroRepository>();
    internal readonly List<ErroApontadoNoCalculo> Gravados = [];

    private CenarioDoApontamento(CenarioDoParecerDaClassificacao banca)
    {
        Banca = banca;
        Apontamentos.When(static a => a.Adicionar(Arg.Any<ErroApontadoNoCalculo>())).Do(c => Gravados.Add(c.Arg<ErroApontadoNoCalculo>()));
        ComAbertos();
    }

    internal CenarioDoParecerDaClassificacao Banca { get; }

    internal static async Task<CenarioDoApontamento> CriarAsync() => new(await CenarioDoParecerDaClassificacao.CriarAsync());

    internal PessoaNoCurso NoCurso(int pessoa) => new(Banca.Pessoas[pessoa], Banca.Calculo.Ofertas.Single().OfertaCursoOrigemId);

    internal ErroApontadoNoCalculo Apontado(PessoaNoCurso? pessoa = null, string texto = Texto, CalculoDaClassificacao? calculo = null) =>
        ErroApontadoNoCalculo.Registrar(calculo ?? Banca.Calculo, Banca.Ato.Vinculos.BancaId, pessoa,
            CenarioDoParecerDaClassificacao.Cifrado(texto), new("outra-conta", "Outra Avaliadora", CenarioDoParecerDaClassificacao.Instante));

    internal void ComAbertos(params ErroApontadoNoCalculo[] abertos) =>
        Apontamentos.ListarSemEncerramentoAsync(Arg.Any<Guid>(), Arg.Any<PessoaNoCurso?>(), Arg.Any<CancellationToken>()).Returns(abertos);

    internal RegistroDoApontamentoDeErro Registro()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.UserId.Returns("conta-da-banca");
        usuario.NomeCompleto.Returns("Avaliadora de Teste");
        ConferenciaDoApontamento conferencia = new(Banca.Disponibilidade(), Banca.ConferenciaDoCalculoDaBanca(), Apontamentos,
            new ComparacaoDoParecer(Banca.Cifrador), Banca.ResultadoPublicado());
        return new(Banca.ConferenciaDaVersao(), conferencia, Banca.Acesso, new(Banca.Cifrador, Apontamentos, usuario));
    }

    internal ApontarErroNaClassificacaoCommand Comando(
        PessoaNoCurso? pessoa = null, string? texto = Texto, Guid? calculoId = null, AtoAutorizadoDaBanca? ato = null) =>
        new(Banca.ProcessoId, ato ?? Banca.Ato, calculoId ?? Banca.Calculo.Id,
            new(pessoa?.InscricaoId, pessoa?.OfertaCursoOrigemId, texto));

    internal AtoAutorizadoDaBanca AtoDeOutraVersao() => new(Guid.NewGuid(), Banca.Ato.Fase, Banca.Ato.TipoFaseOrigemId, Banca.Ato.Vinculos);
}
