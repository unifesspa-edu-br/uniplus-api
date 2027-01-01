namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>
/// Cada recusa da consulta de conta, na ordem: permissão, leitura do corpo e CPF, limite, registro de início, busca e registro
/// final. Para cada caso a sequência completa de chamadas às portas e o desfecho são comparados por inteiro, o que prova
/// também o que não foi chamado antes da hora.
/// </summary>
public sealed class SequenciaDasRecusasDaConsultaPorPortariaTests
{
    private const string Permissao = "permissao.avaliar";
    private const string Corpo = "corpo.ler";
    private const string Limite = "limite.reservar";
    private const string Inicio = "registro.inicio";
    private const string Busca = "keycloak.obter";
    private const string FinalNaoExecutada = "registro.final:BuscaNaoExecutada";
    private const string CorpoComCpf = "{\"cpf\":\"529.982.247-25\"}";

    private static readonly Dictionary<string, CasoDaSequencia> Casos = new(StringComparer.Ordinal)
    {
        ["sem sujeito"] = new(SemSujeitoNaRequisicao, CorpoComCpf, [Permissao], $"recusa:{ProcessoSeletivoErrorCodes.IdentidadeIncompleta}"),
        ["sem permissão"] = new(SemPermissao, CorpoComCpf, [Permissao, FinalNaoExecutada], $"recusa:{AcessoAoProcesso.NaoEncontrado().Code}"),
        ["portaria fora do alcance"] = new(PortariaInexistente, CorpoComCpf, [Permissao, FinalNaoExecutada], $"recusa:{PortariaErrorCodes.NaoEncontrada}"),
        ["corpo ausente"] = new(null, "", [Permissao, Corpo, FinalNaoExecutada], $"recusa:{InvalidRequestErrorCodes.MissingBody}"),
        ["corpo ilegível"] = new(null, "{", [Permissao, Corpo, FinalNaoExecutada], $"recusa:{InvalidRequestErrorCodes.Malformed}"),
        ["CPF vazio"] = new(null, "{}", [Permissao, Corpo, FinalNaoExecutada], "recusa:Cpf.Vazio"),
        ["CPF inválido"] = new(null, "{\"cpf\":\"529.982.247-24\"}", [Permissao, Corpo, FinalNaoExecutada], "recusa:Cpf.Invalido"),
        ["leitura do corpo falhando"] = new(LeituraDoCorpoFalhando, CorpoComCpf, [Permissao, Corpo, FinalNaoExecutada], "excecao:IOException"),
        ["limite excedido"] = new(LimiteExcedido, CorpoComCpf, [Permissao, Corpo, Limite, FinalNaoExecutada], $"recusa:{ConsultaDeContaErrorCodes.LimiteDeConsultasExcedido}:90"),
        ["reserva não confirmada"] = new(ReservaRecusada, CorpoComCpf, [Permissao, Corpo, Limite, FinalNaoExecutada], "excecao:ContasIndisponiveisException"),
        ["registro de início falhando"] = new(RegistroDeInicioFalhando, CorpoComCpf, [Permissao, Corpo, Limite, Inicio], "excecao:RegistroDeAcessoNaoGravadoException"),
        ["conta ausente"] = new(ContaAusente, CorpoComCpf, [Permissao, Corpo, Limite, Inicio, Busca, "registro.final:SemContaDisponivel"], $"recusa:{ConsultaDeContaErrorCodes.ContaNaoEncontrada}"),
        ["conta sem e-mail institucional"] = new(ContaSemEmail, CorpoComCpf, [Permissao, Corpo, Limite, Inicio, Busca, "registro.final:ContaSemEmailInstitucional"], $"recusa:{PortariaErrorCodes.ContaSemEmailInstitucional}"),
        ["Keycloak indisponível"] = new(KeycloakIndisponivel, CorpoComCpf, [Permissao, Corpo, Limite, Inicio, Busca, "registro.final:FalhaNaBusca"], "excecao:ContasIndisponiveisException"),
        ["registro final falhando"] = new(RegistroFinalFalhando, CorpoComCpf, [Permissao, Corpo, Limite, Inicio, Busca, "registro.final:Encontrada"], "excecao:RegistroDeAcessoNaoGravadoException"),
        ["conta encontrada"] = new(null, CorpoComCpf, [Permissao, Corpo, Limite, Inicio, Busca, "registro.final:Encontrada"], "sucesso"),
    };

    public static TheoryData<string> NomesDosCasos => [.. Casos.Keys];

    [Theory]
    [MemberData(nameof(NomesDosCasos))]
    public async Task Consultar_CadaRecusa_ChamaSoAsPortasDeAteOndeChegou(string nome)
    {
        CasoDaSequencia caso = Casos[nome];
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar();
        c.AnotarAsChamadas();
        caso.Preparar?.Invoke(c);
        c.Chamadas.Clear();

        string desfecho = await DesfechoAsync(c, caso);

        c.Chamadas.Should().Equal(caso.Chamadas);
        desfecho.Should().Be(caso.Desfecho);
    }

    private static async Task<string> DesfechoAsync(CenarioDaConsultaPorPortaria c, CasoDaSequencia caso)
    {
        try
        {
            Result<ContaParaPortariaDto> resultado = await c.ConsultarComCorpoAsync(Encoding.UTF8.GetBytes(caso.Corpo));

            return resultado.IsSuccess ? "sucesso" : DescreverRecusa(resultado);
        }
        catch (Exception falha) when (falha is ContasIndisponiveisException or RegistroDeAcessoNaoGravadoException or IOException)
        {
            return $"excecao:{falha.GetType().Name}";
        }
    }

    // O limite é recusa no Result, com o prazo que vai para o Retry-After; as demais falhas seguem exceção.
    private static string DescreverRecusa(Result<ContaParaPortariaDto> resultado) => resultado.Errors[0].TempoRestante is { } prazo
        ? $"recusa:{resultado.Error!.Code}:{prazo.TotalSeconds}"
        : $"recusa:{resultado.Error!.Code}";

    private static void SemSujeitoNaRequisicao(CenarioDaConsultaPorPortaria c)
    {
        c.PodeDesignar = false;
        c.DecisaoForcada = SemSujeito.Instancia;
        c.Verificador.PodeAsync(default!, default!, default).ReturnsForAnyArgs(ResultadoDoAcesso.IdentidadeIncompleta);
    }

    private static void SemPermissao(CenarioDaConsultaPorPortaria c) => c.PodeDesignar = false;

    private static void PortariaInexistente(CenarioDaConsultaPorPortaria c) =>
        c.Portarias.ObterComPessoasDasAnalisesAsync(default, default, default!, default).ReturnsForAnyArgs((Domain.Entities.PortariaDeDesignacao?)null);

    private static void LeituraDoCorpoFalhando(CenarioDaConsultaPorPortaria c) =>
        c.FalhaDaLeituraDoCorpo = new IOException("A leitura do corpo falhou.");

    private static void LimiteExcedido(CenarioDaConsultaPorPortaria c) =>
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new LimiteDeConsultasExcedido(TimeSpan.FromSeconds(90)));

    private static void ReservaRecusada(CenarioDaConsultaPorPortaria c) =>
        c.Limite.ReservarAsync(default!, default!, default).ReturnsForAnyArgs(new ReservaNaoConfirmada());

    private static void RegistroDeInicioFalhando(CenarioDaConsultaPorPortaria c) =>
        c.Registro.RegistrarInicioAsync(default!, default).ReturnsForAnyArgs(Task.FromException(NaoGravado()));

    private static void ContaAusente(CenarioDaConsultaPorPortaria c) =>
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs((ContaEncontrada?)null);

    private static void ContaSemEmail(CenarioDaConsultaPorPortaria c) => c.ContaCom(null);

    private static void KeycloakIndisponivel(CenarioDaConsultaPorPortaria c) =>
        c.Contas.ObterAsync(default!, default).ReturnsForAnyArgs<Task<ContaEncontrada?>>(_ => throw new ContasIndisponiveisException());

    private static void RegistroFinalFalhando(CenarioDaConsultaPorPortaria c) =>
        c.Registro.RegistrarFinalAsync(default!, default, default, default).ReturnsForAnyArgs(Task.FromException(NaoGravado()));

    private static RegistroDeAcessoNaoGravadoException NaoGravado() => new(new InvalidOperationException());

    private sealed record CasoDaSequencia(
        Action<CenarioDaConsultaPorPortaria>? Preparar, string Corpo, string[] Chamadas, string Desfecho);
}
