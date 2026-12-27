namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Manifestacao;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O prazo de 29/01/2027 às 12h a 12/02/2027 às 23h59, em Belém, e a montagem de prazos gravados.</summary>
internal static class PrazosDeTeste
{
    internal const string Conta = "conta-ficticia";

    internal static readonly Guid ProcessoId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    internal static readonly Guid VersaoId = Guid.Parse("00000000-0000-0000-0000-000000000002");
    internal static readonly ChaveLocal FaseChave = ChaveLocal.Criar("fase_habilitacao").Value!;
    internal static readonly TimeZoneInfo Belem = TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId);
    internal static readonly DateTimeOffset Inicio = InstanteEmBelem.Em(2027, 1, 29, 12, 0);
    internal static readonly DateTimeOffset Fim = InstanteEmBelem.Em(2027, 2, 12, 23, 59);
    internal static readonly DateTimeOffset AntesDoInicio = Inicio.AddMicroseconds(-1);
    internal static readonly DateTimeOffset DepoisDoFim = Fim.AddMicroseconds(1);

    internal static PeriodoDaManifestacao Periodo() => Periodo(Inicio, Fim);

    internal static PeriodoDaManifestacao Periodo(DateTimeOffset inicio, DateTimeOffset fim) =>
        PeriodoDaManifestacao.Criar(inicio, fim).Value!;

    internal static PrazoDaManifestacaoConferido Conferido(int chamada, DateTimeOffset inicio, DateTimeOffset fim) =>
        new(NumeroDaChamada.Criar(chamada).Value!, Periodo(inicio, fim));

    internal static PrazoDaManifestacaoDeInteresse Prazo(int chamada = 1) => Prazo(chamada, Inicio, Fim);

    internal static PrazoDaManifestacaoDeInteresse Prazo(int chamada, DateTimeOffset inicio, DateTimeOffset fim) =>
        PrazoDaManifestacaoDeInteresse.Definir(ProcessoId, VersaoId, FaseChave, Conferido(chamada, inicio, fim), Conta, Inicio.AddDays(-10));
}
