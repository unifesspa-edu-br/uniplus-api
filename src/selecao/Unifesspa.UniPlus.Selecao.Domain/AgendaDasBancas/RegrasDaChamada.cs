namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>O que a chamada permite às sessões da banca.</summary>
/// <param name="VersaoConfiguracaoId">A versão da configuração que rege a chamada.</param>
/// <param name="Forma">A forma que a banca declara nessa versão; nula quando não declara nenhuma.</param>
/// <param name="PrimeiroDia">O primeiro dia em que a banca pode se reunir.</param>
/// <param name="Banca">A composição da banca e o que foi declarado para ela.</param>
public sealed record RegrasDaChamada(Guid VersaoConfiguracaoId, FormaDaSessao? Forma, PrimeiroDiaPermitido PrimeiroDia, BancaNoHorario Banca);
